"""Generate both Ashen Front flagships with Blender 4.3 in a clean scene.

blender -b --factory-startup --python-exit-code 2 --python Flagships.py
Append -- --preview to render the two views for each side.
Run in an empty folder to avoid replacing previously hand-edited source art.
"""
import bpy
from mathutils import Vector, Matrix
from math import sin, cos, pi, radians
from pathlib import Path
from struct import pack, unpack_from, iter_unpack
import sys

ROOT = Path(__file__).resolve().parent
V = Vector
TAU = pi*2
white, pearl, steel, stone = 'f6eed8', 'd9d6cb', '8999a9', '525b70'
gold, gilt, bronze, sun = 'efab44', 'ffdd7d', '975020', 'ffed97'
wine, ruby, rose, night = '731337', 'bf2145', 'ea5161', '1b192b'
void, cyan, lake, ice = '0e1522', '69effa', '1fa6bc', 'd5fffa'
rust, red, flame, iron, coal = '8e4125', 'd83320', 'ff6430', '3f4143', '222632'
gray, alloy, horn, ember, darkRed = '787b7c', 'b0a48d', 'f4dca0', 'ffaf24', '6c231d'
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
pigment=bpy.data.materials.new("Kiln | sRGB vertex colour")
pigment.use_nodes=True
attr=pigment.node_tree.nodes.new('ShaderNodeVertexColor')
attr.layer_name='Pigment'
attr.location=(-360,160)
principled=pigment.node_tree.nodes.get('Principled BSDF')
principled.inputs['Roughness'].default_value=.66
pigment.node_tree.links.new(attr.outputs[0],principled.inputs['Base Color'])
vertices, faces, pigments, lookup = [], [], [], {}

def face(ring,colour):
    indices=[]
    for point in ring:
        v=tuple(point)
        if v not in lookup:
            lookup[v]=len(vertices)
            vertices.append(v)
        indices.append(lookup[v])
    assert len(set(indices))==len(indices)>=3
    faces.append(indices)
    pigments.append((*bytes.fromhex(colour),255))

def loft(rows,colours):
    if isinstance(colours,str):
        colours=[colours]*(len(rows)-1)
    assert len(colours)==len(rows)-1
    face(rows[0][::-1],colours[0])
    for a,b,c in zip(rows,rows[1:],colours):
        for i in range(len(a)):
            j=(i+1)%len(a)
            face((a[i],a[j],b[j],b[i]),c)
    face(rows[-1],colours[-1])

def profile(x,y,spec,colours,cut=.25):
    rows=[]
    for z,w,d,*drift in spec:
        dx,dy=drift or (0,0)
        a,b=w/2,d/2
        k=min(a,b)*cut
        outline=((-a+k,-b),(a-k,-b),(a,-b+k),(a,b-k),(a-k,b),(-a+k,b),(-a,b-k),(-a,-b+k)) if k else ((-a,-b),(a,-b),(a,b),(-a,b))
        rows.append([(x+dx+u,y+dy+v,z) for u,v in outline])
    loft(rows,colours)

def box(x,y,z,w,d,h,colour,taper=1,cut=0,drift=(0,0)):
    profile(x,y,[(z,w,d),(z+h,w*taper,d*taper,*drift)],colour,cut)

def tube(a,b,r,c,top=None,n=8):
    a,b=V(a),V(b)
    normal=(b-a).normalized()
    dx=normal.cross(V((0,0,1) if abs(normal.z)<.95 else (1,0,0))).normalized()
    dy=normal.cross(dx)
    rows=[]
    for center,radius in ((a,r),(b,r if top is None else top)):
        rows.append([center+radius*(dx*cos(TAU*i/n)+dy*sin(TAU*i/n)) for i in range(n)])
    loft(rows,c)

def vertical(x,y,z,r,h,c,top=None,n=8):
    tube((x,y,z),(x,y,z+h),r,c,top,n)

def front(x,y,z,r,d,c,n=8):
    tube((x,y,z),(x,y+d,z),r,c,n=n)

def track_chassis(green):
    trim=rust if green else gold
    accent=red if green else ruby
    plate=red if green else white
    box(0,0,.36,2.63,4.3,.68,iron,cut=.21)
    profile(0,0,[(.56,2.3,4.13),(1.04,2.65,4.62),(1.20,2.62,4.61),(1.5,2.2,4.04)],
            [coal,trim,plate],.24)
    for sign in (-1,1):
        x=1.34*sign
        # Individual bands close around a bevelled cast crawler unit.
        loop=[(-1.87,.07),(1.87,.07),(2.30,.37),(2.30,.89),(1.95,1.14),(-1.95,1.14),(-2.30,.89),(-2.30,.37)]
        loft([[(x+u,y,z) for y,z in loop] for u in (-.34,.34)],coal)
        for i,(y,z) in enumerate(loop):
            start,end=V((0,y,z)),V((0,*loop[(i+1)%len(loop)]))
            delta=end-start
            tread=delta.normalized()
            outward=tread.cross(V((1,0,0)))
            count=max(1,round(delta.length/.39))
            for j in range(count):
                middle=start+delta*((j+.5)/count)
                half=tread*(.415*delta.length/count)
                loft([[middle+half*v+outward*q+V((x+u,0,0)) for v,q in [(-1,-.04),(1,-.04),(1,.056),(-1,.056)]] for u in (.38,-.38)],iron)
        for y in (-1.81,-.91,0,.91,1.81):
            for inner,outer,r,c in ((.335,.373,.432,void),(.37,.395,.337,gray if green else steel),
                                     (.39,.416,.23,rust if green else stone),(.414,.444,.125,alloy if green else gilt)):
                tube((x+sign*inner,y,.59),(x+sign*outer,y,.59),r,c,n=8)
        profile(x,0,[(1,.83,4.65),(1.22,.83,4.65),(1.44,.71,4.30)],[trim,plate],.34)
        for j in (-1,0,1):
            y=j*1.42
            box(x,y,.86,.89,1.23,.41,accent if j==0 else plate,.98,.22)
            box(x,y,1.23,.91,1.23,.065,trim,1,.21)
            for t in (-1,1):
                tube((x+sign*.436,y+t*.39,1.08),(x+sign*.47,y+t*.39,1.08),.07,alloy if green else gilt,n=6)
        for y in (-1.58,-1.31,-1.04,1.04,1.31,1.58):
            box(x,y,1.424,.57,.112,.06,iron if green else bronze)
        box(x,2.135,1.14,.53,.34,.33,coal,.85,.4)
        front(x,2.28,1.30,.125,.09,ember if green else ice)

def aurora():
    track_chassis(False)
    # Central processional shrine, ridge gilding and bright stained-glass bays.
    profile(0,-.51,[(1.33,2.32,2.98),(1.67,2.55,2.96),(1.82,2.55,2.96),(2.68,2.05,2.75),(2.81,2.18,2.83)],
            [wine,gold,white,bronze],.21)
    profile(0,-.53,[(2.79,2.3,2.9),(2.94,2.19,2.8),(3.43,.49,2.49),(3.51,.3,2.38)],
            [gilt,wine,gold],.12)
    for s in (-1,1):
        for y in (-1.41,-.55,.31):
            # Ceremonial lancets mounted on each flank.
            box(s*1.19,y,1.83,.23,.56,.48,stone,.98)
            box(s*1.19,y,2.31,.23,.55,.36,stone,.08)
            box(s*1.24,y,1.88,.19,.31,.38,cyan)
            box(s*1.24,y,2.26,.19,.31,.28,lake,.1)
            box(s*1.34,y,1.47,.18,.66,.34,pearl,1,.16)
        for y in (-1.83,-.98,-.12,.74):
            box(s*1.4,y,1.44,.34,.21,1.37,white,.55,.3,(-s*.32,0))
            box(s*1.4,y,1.61,.37,.28,.12,gold,1,.22)
            tube((s*1.10,y,2.88),(s*.11,y,3.49),.063,gold,n=5)
        # Brass corner turrets, luminous tips and twin pennants.
        for y in (-1.69,.73):
            x=s*1.11
            vertical(x,y,2.53,.26,.34,gold)
            vertical(x,y,2.87,.215,.45,white,.145)
            vertical(x,y,3.32,.16,.12,gilt)
            vertical(x,y,3.44,.13,.33,cyan,.018)
        for y in (-1.18,.15):
            x=s*1.56
            box(x,y,1.34,.155,.52,.78,wine,1,.08)
            box(x,y,1.13,.04,.06,.22,gold,3)
            box(x,y,2.07,.19,.62,.1,gilt)
            box(s*1.647,y,1.45,.025,.14,.54,gold)
    profile(0,1.52,[(1.24,2.27,1.67),(1.52,2.09,1.54),(1.71,1.8,1.35),(1.82,1.53,1.18)],
            [white,gold,white],.42)
    box(0,2.31,.63,.83,.23,.9,wine,1.18,.28)
    box(0,2.42,.55,.71,.11,.14,gold)
    front(0,2.405,1.14,.245,.07,gold,8)
    front(0,2.463,1.14,.14,.04,cyan,8)
    for s in (-1,1):
        tube((0,2.469,.85),(s*.43,2.444,1.26),.045,gilt,.021,4)
    # Outer solar rays tilted slightly skyward. The halo is legible from above.
    center=V((0,.79,3.30))
    axis=V((0,.81,.585)).normalized()
    right=V((1,0,0))
    up=right.cross(axis)
    def pt(angle,r):
        return center+r*(right*cos(angle)+up*sin(angle))
    for i in range(16):
        angle=TAU*i/16
        tube(pt(angle,.79),pt(angle+TAU/16,.79),.085,gilt,n=5)
        tip=1.56 if i%4==0 else 1.30 if i%2==0 else 1.05
        tube(pt(angle,.73),pt(angle,tip),.147 if i%2==0 else .09,gold,.018,4)
    tube(center-axis*.18,center+axis*.12,.57,bronze,.61,12)
    tube(center+axis*.12,center+axis*.18,.53,sun,.49,12)
    tube(center+axis*.18,center+axis*.34,.415,lake,.385,8)
    tube(center+axis*.34,center+axis*.53,.385,cyan,.155,8)
    tube(center+axis*.53,center+axis*.56,.155,ice,.13,8)
    # Bow power crystal.
    vertical(0,1.56,1.78,.44,.18,bronze,.4)
    vertical(0,1.56,1.96,.41,.105,gilt)
    vertical(0,1.56,2.06,.19,.4,lake,.335,6)
    vertical(0,1.56,2.46,.335,.55,cyan,.018,6)

def thunder():
    track_chassis(True)
    profile(0,-.14,[(1.28,2.34,3.98),(1.73,2.91,3.79),(2.02,2.87,3.68),(2.74,2.33,2.84),(2.91,1.94,2.6)],
            [darkRed,rust,red,flame],.36)
    # Furnace casing and bright steel cooling ribs on the roof.
    vertical(0,-.53,2.86,.96,.19,iron,.95,12)
    vertical(0,-.53,3.03,.82,.17,rust,.73,12)
    vertical(0,-.53,3.19,.625,.025,ember,n=12)
    for i in range(-2,3):
        box(i*.23,-.53,3.20,.12,1.21-.13*abs(i),.12,iron,1,.4)
    for i in range(10):
        angle=i*TAU/10
        vertical(.825*cos(angle),-.53+.825*sin(angle),3.021,.07,.085,alloy,n=6)
    for s in (-1,1):
        for i in range(3):
            y=-1.37+i*.89
            box(s*1.46,y,1.45,.47,.73,.81,red if i!=1 else gray,.69,.34,(-s*.19,0))
            for t in (-1,1):
                tube((s*1.555,y+t*.18,1.77),(s*1.677,y+t*.18,1.77),.07,alloy,n=6)
        # Tall paired exhaust stacks, visible hollow rims and hot cores.
        for i in range(2):
            x,y=s*(.83+.44*i),-1.72+.65*i
            h=4.04+.39*(1-i)+s*.065
            radius=.315-i*.082
            vertical(x,y,1.98,radius*1.19,1.19,iron)
            vertical(x,y,3.14,radius*.91,h-3.14,rust if i else coal)
            vertical(x,y,3.12,radius*1.13,.21,alloy)
            vertical(x,y,h-.49,radius*1.02,.28,red if i else rust)
            vertical(x,y,h-.22,radius*1.17,.22,gray, radius*1.26)
            vertical(x,y,h-.004,radius,.02,void)
            vertical(x,y,h+.014,radius*.53,.008,flame)
        # Heavy riveted front and an asymmetrical crown.
        box(s*1.17,1.43,1.35,.83,1.23,.95,red if s<0 else rust,.79,.33,(-s*.17,-.32))
        for j in range(3):
            front(1.22*s,2.043-j*.076,1.48+j*.27,.07,.09,alloy,6)
        tube((s*1.2,.9,2.04),(s*1.66,.69,2.84),.19,horn,.045,6)
    # Oversized metal underbite, broad soot-black mouth and crooked teeth.
    box(0,1.98,.65,2.42,.93,.46,rust,1.07,.34)
    box(0,1.99,1.10,2.21,.59,.86,void,1.03,.28)
    box(0,1.42,1.90,2.42,1.67,.66,red,.89,.36,(0,-.22))
    for j in range(-3,4):
        x=.27*j
        h=.32+.115*((j+4)%3)
        box(x,2.34,1.09,.234,.21,h,horn,.11,.06,(-.055,0))
    for j in range(6):
        x=(j-2.5)*.273
        h=.34+.09*(j%2)
        box(x,2.28,1.93-h,.044,.037,h,alloy,5.5,.1,(.02,0))
    for s in (-1,1):
        tube((s*1.01,2.27,.93),(s*1.27,2.42,1.57),.23,horn,.162,6)
        tube((s*1.27,2.42,1.57),(s*1.38,2.32,2.12),.162,horn,.012,6)
        tube((s*.19,2.193,2.13),(s*.96,2.054,2.40),.209,coal,.207,6)
        tube((s*.27,2.365,2.14),(s*.88,2.249,2.36),.115,ember,.103,6)
        tube((s*.085,2.283,2.29),(s*1.02,2.052,2.68),.135,darkRed,.202,6)
        box(s*.60,1.37,2.51,.27,1.26,.21,iron,.93,.2,(0,-.13))
        for j in range(3):
            vertical(s*.60,1.68-.41*j,2.69,.071,.09,alloy,n=6)
    box(0,2.16,1.89,.55,.41,.67,iron,.69,.38,(0,-.08))
    front(0,2.33,2.13,.081,.05,alloy,6)
    for j in range(-2,3):
        box(j*.35,2.45,.72,.20,.083,.32,ember if j%2 else coal,.92,0,(.157,0))

def export(name):
    mesh=bpy.data.meshes.new(name)
    # Stacked parts can have an identical end cap. Remove both internal faces
    # after verifying they have opposite winding.
    caps={}
    internal=set()
    for i,poly in enumerate(faces):
        key=tuple(sorted(poly))
        if key in caps:
            twin=caps[key]
            other=faces[twin]
            start=other.index(poly[0])
            assert all(v==other[(start-j)%len(poly)] for j,v in enumerate(poly))
            internal.update((i,twin))
        else:
            caps[key]=i
    faces[:]=[p for i,p in enumerate(faces) if i not in internal]
    pigments[:]=[c for i,c in enumerate(pigments) if i not in internal]
    bounds=[(min(v[i] for v in vertices),max(v[i] for v in vertices)) for i in range(3)]
    offsets=[(a+b)/2 for a,b in bounds]
    offsets[2]=bounds[2][0]
    scales=[extent/(b-a) for (a,b),extent in zip(bounds,(3.6,5.0,4.5))]
    mesh.from_pydata([tuple((v[i]-offsets[i])*scales[i] for i in range(3)) for v in vertices],[],faces)
    if mesh.validate(verbose=True):
        raise ValueError('Bad mesh '+name)
    mesh.update()
    mesh.calc_loop_triangles()
    mesh.materials.append(pigment)
    mesh.color_attributes.new(name='Pigment',type='BYTE_COLOR',domain='CORNER')
    motion=mesh.attributes.new(name='Motion',type='INT',domain='FACE')
    pigment_attr=mesh.color_attributes['Pigment']
    for poly in mesh.polygons:
        rgba=pigments[poly.index]
        motion.data[poly.index].value=rgba[3]
        for loop in poly.loop_indices:
            pigment_attr.data[loop].color_srgb=tuple(c/255 for c in rgba)
    obj=bpy.data.objects.new(name,mesh)
    scene.collection.objects.link(obj)
    packed={}
    indices=[]
    for tri in mesh.loop_triangles:
        a,b,c=tri.vertices
        p,q,r=(mesh.vertices[i].co for i in (a,b,c))
        normal=(q-p).cross(r-p)
        if normal.length<1e-8:
            raise ValueError('Degenerate triangle')
        normal.normalize()
        # Reversing the winding compensates for the Blender Y/Z swap.
        for i in (a,c,b):
            v=mesh.vertices[i].co
            key=(v.x,v.z,v.y,*(round(t,5) for t in (normal.x,normal.z,normal.y)),*pigments[tri.polygon_index])
            indices.append(packed.setdefault(key,len(packed)))
    path=ROOT/(name+'.bytes')
    with path.open('wb') as out:
        out.write(pack('<ii',len(packed),len(indices)))
        for key in packed:
            out.write(pack('<6f4B',*key))
        out.write(pack('<%di'%len(indices),*indices))
    verify(path)
    vertices.clear()
    faces.clear()
    lookup.clear()
    pigments.clear()
    return obj

def verify(path):
    raw=path.read_bytes()
    count,size=unpack_from('<ii',raw)
    end=8+count*28
    assert 0<count<18000 and 0<size and size%3==0 and len(raw)==end+size*4
    data=list(iter_unpack('<6f4B',raw[8:end]))
    for i,limits in enumerate([(-1.8,1.8),(0,4.5),(-2.5,2.5)]):
        assert abs(min(p[i] for p in data)-limits[0])<1e-5
        assert abs(max(p[i] for p in data)-limits[1])<1e-5
    assert all(v[9]==255 and abs(V(v[3:6]).length-1)<.0001 for v in data)
    for triangle in iter_unpack('<3i',raw[end:]):
        assert 0<=min(triangle)<max(triangle)<count
        a,b,c=(data[i] for i in triangle)
        assert a[3:]==b[3:]==c[3:]
        p,q,r=(V(v[:3]) for v in (a,b,c))
        assert (q-p).cross(r-p).normalized().dot(V(a[3:6]))>.9999
    print(path.name,count,'vertices',size//3,'triangles',len(set(v[6:] for v in data)),'colours. Verified bounds, winding, normals, indices and Motion.')

aurora()
left=export('aurora')
thunder()
right=export('thunder')
left.location.x=-3.45
right.location.x=3.45
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type=='VIEW_3D':
            area.spaces.active.region_3d.view_distance=14
            area.spaces.active.shading.color_type='VERTEX'
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/'Flagships.blend'),compress=True)
if '--preview' in sys.argv:
    scene.render.engine='CYCLES'
    scene.cycles.device='CPU'
    scene.cycles.samples=4
    scene.cycles.max_bounces=1
    scene.cycles.use_denoising=False
    scene.render.threads_mode='FIXED'
    scene.render.threads=3
    scene.render.resolution_x=1000
    scene.render.resolution_y=900
    scene.render.resolution_percentage=100
    scene.render.image_settings.file_format='PNG'
    scene.render.filepath=str(ROOT/'Flagships.png')
    scene.view_settings.view_transform='Standard'
    scene.world=bpy.data.worlds.new('Overcast')
    scene.world.use_nodes=True
    world=scene.world.node_tree.nodes['Background']
    world.inputs[0].default_value=(.486,.52,.63,1)
    world.inputs[1].default_value=.89
    for direction,power,colour in [((5,-2,7),2.71,(1,.91,.79)),((-3,4,4),1.86,(.75,.84,1))]:
        sun=bpy.data.lights.new('Sun','SUN')
        sun.energy=power
        sun.color=colour
        lamp=bpy.data.objects.new('Sun',sun)
        lamp.rotation_euler=(-V(direction)).to_track_quat('-Z','Y').to_euler()
        scene.collection.objects.link(lamp)
    camera=bpy.data.cameras.new('View')
    camera.type='ORTHO'
    camera.ortho_scale=14.5
    scene.camera=bpy.data.objects.new('Camera',camera)
    scene.camera.location=(0,0,15)
    scene.collection.objects.link(scene.camera)
    for col,source in enumerate((left,right)):
        source.hide_render=True
        for row,pitch in enumerate((-61,-35)):
            obj=source.copy()
            scene.collection.objects.link(obj)
            obj.hide_render=False
            mat=Matrix.Rotation(radians(pitch),3,'X') @ Matrix.Rotation(radians(147 if row==0 else -143),3,'Z')
            points=[mat @ v.co for v in obj.data.vertices]
            centers=[(min(v[k] for v in points)+max(v[k] for v in points))*.5 for k in range(3)]
            obj.rotation_euler=mat.to_euler()
            obj.location=V(((col-.5)*7.11,(.5-row)*6.39,3.92))-V(centers)
    bg=bpy.data.materials.new('Charcoal')
    bg.use_nodes=True
    bg.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value=(.012,.021,.035,1)
    bpy.ops.mesh.primitive_plane_add(size=19,location=(0,0,0))
    bpy.context.object.data.materials.append(bg)
    bpy.ops.render.render(write_still=True)
