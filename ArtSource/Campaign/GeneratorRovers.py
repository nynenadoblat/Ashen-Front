"""Campaign transport illustrations for Ashen Front.
Blender 4.3: blender -b --factory-startup --python-exit-code 2 --python GeneratorRovers.py
The mesh primitives and the flat Pigment material follow the project's forge.py.
"""
from pathlib import Path
from math import pi, cos, sin, radians, sqrt

import bpy
from mathutils import Vector, Matrix

HERE = Path(__file__).resolve().parent
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
source = bpy.data.collections.new('ASHEN FRONT | source models')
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
mesh_index={}; coords=[]; faces=[]; tones=[]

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


graphite='394559'; tire='1a1d25'; tread='303340'; blue='14364a'; glass='277da8'
orange='ec4925'; yellow='ffaa20'; teal='19acac'; mint='92f4dc'; navy='213040'
sides=(-1,1)
# The small wheel bolts are subpixel at the battle camera distance.
wheel_bolts = globals().get('wheel_bolts', True)

def wheel(x,y,z,r,s,trim,tracks=False):
    def hub(offset,depth,radius,colour,n=14):
        a=x+s*offset*r
        bar((a,y,z),(a+s*r*depth,y,z),radius*r,colour,n=n)
    hub(-.395,.79,1,tire,16)
    hub(.38,.045,.82,graphite)
    hub(.405,.045,.72,alloy if not tracks else steel)
    hub(.435,.042,.61,coal)
    hub(.449,.063,.41,trim,8)
    hub(.495,.054,.25,graphite,8)
    hub(.525,.054,.131,pearl,6)
    if wheel_bolts:
        for i in range(8):
            a=TURN*i/8
            Y,Z=y+.518*r*cos(a),z+.518*r*sin(a)
            bar((x+.46*s*r,Y,Z),(x+.49*s*r,Y,Z),.044*r,steel,n=5)
    if not tracks:
        for i in range(16):
            a=TURN*i/16
            Y,Z=y+.996*r*cos(a),z+.996*r*sin(a)
            bar((x-.39*r,Y,Z),(x+.39*r,Y,Z),.124*r,tread,n=4)

def grille(y,z,w,trim):
    body((0,y,z),w,.19,.38,void,.94,cut=.36)
    for i in range(-3,4):
        body((i*w*.11,y+.096,z+.045),.064,.06,.285,graphite)
    for s in sides:
        x=s*(w*.5+.21)
        body((x,y-.04,z+.03),.4,.19,.29,graphite,cut=.25)
        body((x,y+.058,z+.1),.32,.043,.14,trim,cut=.24)
        body((x,y+.085,z+.14),.26,.02,.069,white)
    body((0,y-.017,z-.158),w+.96,.295,.18,steel,.94,cut=.39)
    body((0,y+.04,z-.216),w*.8,.21,.122,coal,.94,cut=.25)

def hound():
    body((0,0,.38),1.67,4.26,.39,coal,1.08,cut=.34)
    body((0,0,.73),1.91,4.43,.226,yellow,1.06,cut=.38)
    body((0,-.03,.94),2.0,4.38,.29,white,(.89,.9),drift=(0,-.15),cut=.35)
    # Swept-back windscreen and tubular cage.
    body((0,-.22,1.17),1.79,2.35,.64,blue,(.74,.56),drift=(0,-.16),cut=.31)
    body((0,-.251,1.281),1.748,2.234,.389,glass,(.845,.699),drift=(0,-.104),cut=.31)
    body((0,-.41,1.758),1.583,1.59,.115,graphite,.94,cut=.34)
    body((0,-.45,1.865),1.42,1.35,.07,yellow,.83,cut=.3)
    body((0,1.401,1.13),.84,1.043,.175,yellow,(.84,1),drift=(0,-.04),cut=.17)
    for i in range(3):
        body((0,1.56-i*.195,1.297),.49,.114,.033,coal)
    body((0,-1.72,1.189),1.435,1.02,.27,graphite,.88,cut=.19)
    for i in range(4):
        body((0,-1.53-i*.151,1.438),.87,.077,.056,steel,cut=.35)
    for s in sides:
        for y in (-1.53,1.47):
            wheel(1.1*s,y,.604,.56,s,yellow)
            body((s*1.095,y,1.227),.63,1.36,.153,yellow,(.96,.78),cut=.35)
            body((s*1.102,y,1.37),.33,.905,.045,graphite,cut=.25)
        bar((s*.934,-.65,1.178),(s*.703,-.711,1.79),.074,graphite)
        bar((s*.67,-1,1.814),(s*.772,-1.918,1.13),.092,yellow)
        bar((s*1.045,-1.035,.685),(s*1.045,.989,.685),.126,steel)
        body((s*.958,-.147,.734),.168,1.472,.42,graphite,(.84,.73),cut=.33)
        for i in range(3):
            body((s*1.052,-.601+i*.228,.768),.047,.155,.318,yellow,drift=(0,.167))
        body((s*.954,.507,1.285),.247,.15,.135,coal,cut=.27)
    grille(2.216,.738,1.057,cyan)
    for s in sides:
        bar((s*.929,.041,1.193),(s*.697,-.064,1.77),.066,graphite,n=4)
        bar((s*.677,.828,1.196),(s*.53,.193,1.776),.072,graphite,n=4)
        bar((s*.664,2.231,.647),(s*.591,2.357,.897),.048,coal)
        bar((s*.591,2.357,.897),(s*.408,2.367,.984),.048,coal)
    bar((-.41,2.367,.984),(.41,2.367,.984),.048,coal)
    bar((0,.959,1.222),(0,.234,1.809),.031,navy,n=4)
    for i in range(4):
        disc(((i-1.5)*.262,.167,1.963),.126,.146,graphite,8)
        disc(((i-1.5)*.262,.306,1.963),.088,.041,sun,8)
    bar((-.62,-1,1.79),(-.62,-1.42,2.337),.044,steel,.018)
    body((-.62,-1.42,2.308),.06,.062,.102,heat,n=6)

def hauler():
    body((0,0,.49),1.988,6.46,.51,coal,1.04,cut=.15)
    body((0,0,.956),2.213,6.51,.338,steel,(1.05,.99),cut=.23)
    # Separate cab and load bay.
    body((0,2.001,1.11),2.371,2.484,.612,orange,(.975,.96),cut=.25)
    body((0,1.97,1.717),2.281,2.278,.534,blue,(.91,.835),drift=(0,-.16),cut=.23)
    body((0,1.92,1.794),2.262,2.323,.348,glass,(.952,.888),drift=(0,-.104),cut=.23)
    body((0,1.784,2.223),2.255,2.178,.177,orange,.914,cut=.21)
    body((0,1.746,2.393),1.743,1.579,.166,pearl,.881,cut=.22)
    body((0,2.999,1.712),.113,.306,.526,graphite,drift=(0,-.334))
    for s in sides:
        bar((s*.937,2.991,1.723),(s*.87,2.679,2.241),.067,graphite,n=4)
        bar((s*1.143,1.822,1.724),(s*1.029,1.822,2.249),.052,navy,n=4)
        bar((s*1.097,2.408,1.775),(s*1.377,2.427,1.882),.038,graphite,n=4)
        body((s*1.356,2.427,1.801),.189,.131,.302,graphite,cut=.29)
        body((s*1.355,2.487,1.885),.123,.042,.165,steel)
    for s in sides:
        for y in (-2.518,-1.074,2.109):
            wheel(s*1.249,y,.703,.639,s,orange)
            body((s*1.211,y,1.387),.721,1.429,.151,graphite,(1,.89),cut=.23)
        body((s*1.114,1.381,1.589),.199,.503,.742,orange,(.76,1),cut=.13)
        body((s*1.214,2.128,1.569),.059,1.621,.113,white)
        body((s*1.129,.491,1.035),.392,.492,.963,graphite,cut=.3)
        for z,c,r,h in ((1.953,steel,.17,.661),(2.596,coal,.19,.11),(2.694,orange,.179,.11)):
            body((s*1.129,.48,z),2*r,2*r,h,c,n=8)
        body((s*1.129,.48,2.804),.22,.22,.02,void,n=8)
        body((s*1.143,.44,.544),.644,1.436,.751,alloy,.9,cut=.25)
        for y in (.01,.836):
            body((s*1.452,y,.581),.088,.15,.612,graphite)
    for j in range(2):
        y=-2.376+j*1.694
        body((0,y,1.308),2.445,1.624,1.083,graphite,.986,cut=.17)
        body((0,y,2.365),2.405,1.666,.161,stone,.93,cut=.287)
        for s in sides:
            body((s*1.205,y,1.485),.116,1.536,.806,navy,cut=.19)
            for i in range(5):
                body((s*1.274,y-.47+i*.238,1.524),.083,.11,.7,steel,drift=(0,.12))
            for side in sides:
                Y=y+side*.697
                body((s*1.299,Y,1.311),.134,.173,1.144,orange,cut=.17)
            body((0,y+s*.697,2.423),2.573,.172,.073,orange,cut=.23)
        body((0,y,2.517),1.614,.8,.033,graphite,cut=.24)
        for s in sides:
            body((s*.707,y,2.538),.113,.779,.022,steel,cut=.19)
            body((s*1.304,y,1.818),.06,.526,.206,navy,cut=.15)
            body((s*1.339,y,1.846),.026,.293,.131,yellow,cut=.18)
            for side in sides:
                body((s*1.358,y+side*.697,1.541),.039,.17,.244,pearl,cut=.18)
    grille(3.219,.865,1.32,sun)
    for i in range(5):
        body((0,3.224,1.268+i*.086),1.553,.142,.038,coal)
    for s in sides:
        body((s*.781,2.494,2.393),.269,.302,.139,heat,cut=.33)

def bastion():
    body((0,0,.39),2.36,5.13,.733,graphite,(1.05,1.045),cut=.282)
    body((0,-.043,1.033),2.83,5.405,.347,teal,(.936,.927),cut=.249)
    body((0,-.241,1.36),2.589,4.92,.467,stone,(.866,.863),drift=(0,-.233),cut=.243)
    body((0,-.513,1.765),2.138,4.103,.172,white,.917,cut=.193)
    body((0,.579,1.922),2.057,1.994,.33,void,(.827,.66),drift=(0,-.162),cut=.23)
    body((0,.544,2.01),2.019,1.889,.119,glass,(.939,.853),drift=(0,-.078),cut=.231)
    for s in sides:
        bar((s*.852,1.416,1.915),(s*.698,.994,2.208),.086,navy,n=4)
        bar((s*1.028,.413,1.915),(s*.845,.27,2.239),.065,navy,n=4)
        bar((s*.993,-.076,1.915),(s*.818,-.165,2.231),.051,navy,n=4)
    bar((0,1.562,1.942),(0,1.032,2.212),.051,navy,n=4)
    body((0,.379,2.208),1.972,1.634,.152,teal,.863,cut=.216)
    body((0,.379,2.354),.374,1.351,.035,pearl,.862,cut=.21)
    for s in sides:
        body((s*.374,.395,2.354),.136,1.33,.028,navy,.91,cut=.19)
    body((0,-1.267,1.885),1.74,1.707,.227,graphite,.946,n=8)
    body((0,-1.267,2.102),1.41,1.396,.162,pearl,.87,n=8)
    body((0,-1.267,2.244),.971,.96,.09,teal,.92,n=8)
    body((0,-1.267,2.331),.57,.564,.045,graphite,n=8)
    for s in sides:
        x=s*1.323
        body((x,0,.076),.695,4.383,.886,tire,(1,1.15),cut=.23)
        for end in sides:
            bar((x-.374,end*2.073,.578),(x+.367,end*2.073,.578),.53,tire,n=14)
        for y in (-2.079,-1.049,0,1.049,2.079):
            wheel(s*1.53,y,.584,.413,s,teal,True)
        for i in range(20):
            y=-2.22+i*.234
            body((x,y,.012),.873,.206,.191,graphite,cut=.131)
        for end in sides:
            for i in range(-3,4):
                a=i*TURN/14
                Y=end*(2.072+.52*cos(a))
                Z=.578+.52*sin(a)
                bar((x-.42,Y,Z),(x+.42,Y,Z),.165,graphite,n=4)
        for i in range(4):
            y=-1.984+i*1.303
            body((x,y,.821),.903,1.278,.288,navy,(1.11,1),cut=.31)
            body((s*1.43,y,1.045),.821,1.243,.59,teal if i in (0,3) else pearl,(.811,.811),cut=.314)
            body((s*1.395,y,1.621),.559,.783,.071,graphite,cut=.291)
            body((s*1.784,y,.834),.092,.689,.175,steel,cut=.244)
            if i in (1,2):
                body((s*1.822,y,1.098),.114,.277,.439,teal,drift=(-s*.065,.25))
        body((s*.638,1.973,1.604),.439,.325,.139,navy,cut=.21)
        body((s*.638,2.133,1.627),.287,.045,.09,mint)
        for i in range(4):
            body((s*1.407,-2.164+i*.155,1.68),.405,.072,.059,steel)
    grille(2.619,.733,1.53,cyan)
    body((0,2.576,1.146),1.265,.178,.221,teal,.89,cut=.21)
    body((0,2.631,1.169),.588,.128,.164,pearl,.92,cut=.181)
    for s in sides:
        bar((s*.93,-1.81,1.841),(s*.93,-2.099,2.598),.047,steel,.018)
        body((s*.93,-2.099,2.584),.076,.076,.081,mint,n=6)

def build(name, factor=1):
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
    mesh_index.clear(); coords.clear(); faces.clear(); tones.clear()
    return obj

if __name__ == '__main__':
    # Lean CPU preview. No GPU dependency on the target notebook.
    scene.render.engine='CYCLES'
    scene.cycles.device='CPU'
    scene.cycles.samples=28
    scene.cycles.max_bounces=1
    scene.cycles.use_denoising=False
    scene.render.threads_mode='FIXED'
    scene.render.threads=2
    scene.render.resolution_percentage=100
    scene.render.resolution_x=512
    scene.render.resolution_y=256
    scene.render.image_settings.file_format='PNG'
    scene.render.film_transparent=True
    scene.render.image_settings.color_mode='RGBA'
    scene.view_settings.view_transform='Standard'
    scene.world=bpy.data.worlds.new('Overcast ambience')
    scene.world.use_nodes=True
    world=scene.world.node_tree.nodes.get('Background')
    world.inputs[0].default_value=(.481,.564,.686,1)
    world.inputs[1].default_value=1.042
    for idx, (direction,power,colour) in enumerate([
            ((4,5,5),2.95,(1,.899,.78)),((-4,-4,4),2.91,(.792,.835,1)),((-4,-6,2),.47,(1,.897,.887))]):
        light=bpy.data.lights.new('Sun'+str(idx),'SUN')
        light.energy=power; light.color=colour
        light.angle=.226
        emitter=bpy.data.objects.new(light.name,light)
        scene.collection.objects.link(emitter)
        emitter.rotation_euler=(-V(direction)).to_track_quat('-Z','Y').to_euler()
    cam=bpy.data.cameras.new('Catalogue')
    cam.type='ORTHO'
    cam.ortho_scale=8.10
    scene.camera=bpy.data.objects.new('Camera',cam)
    scene.collection.objects.link(scene.camera)

    for i,(create,angle,elevation) in enumerate(((hound,31,14),(hauler,24,13),(bastion,34,19))):
        create()
        model=build('Rover'+str(i))
        direction=V((cos(radians(angle)),sin(radians(angle)),0))*cos(radians(elevation))
        direction.z=sin(radians(elevation))
        look=(-direction).to_track_quat('-Z','Y')
        points=[look.inverted() @ v.co for v in model.data.vertices]
        bounds=[(min(p[j] for p in points),max(p[j] for p in points)) for j in range(3)]
        center=look @ V([sum(a)/2 for a in bounds])
        cam.ortho_scale=max((b-a)*q for (a,b),q in zip(bounds,(1.065,2.17)))
        scene.camera.location=center+direction*16
        scene.camera.rotation_euler=look.to_euler()
        scene.render.filepath=str(HERE/(model.name+'.png'))
        bpy.ops.render.render(write_still=True)
        model.hide_render=True
