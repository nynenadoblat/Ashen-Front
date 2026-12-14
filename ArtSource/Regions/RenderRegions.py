"""Ashen Front. Rebuild the province dioramas and faction variants with Blender 4.3.

blender --background --factory-startup --python-exit-code 2 --python RenderRegions.py
Append -- 3 5 to render individual map IDs or -- 0Orks 10Sisters for variants.
Put this file in ArtSource/Regions.
Reads the game's binary mesh library. Writes only Province<ID>.png beside this file.
"""
from pathlib import Path
from math import pi, sin, cos, radians, sqrt
from random import Random
from struct import unpack_from, iter_unpack
from functools import lru_cache
import sys
import bpy
from mathutils import Vector as V, Matrix

if not bpy.app.background:
    raise RuntimeError('Run in background Blender with factory startup.')
ROOT = Path(__file__).resolve().parent
ASSETS = ROOT.parents[1]/'Assets'/'Ashen'/'Resources'/'Models'
LIBRARY = [ASSETS] if ASSETS.exists() else [ROOT.parent/'art'/'Models', ROOT.parent/'cityart']
CARDS = {str(i):(i,False) for i in range(11)}
CARDS.update({'0Orks':(0,True),'10Sisters':(10,True)})
TARGETS = sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else CARDS
W,H = 512,288
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.render.engine = 'CYCLES'
scene.cycles.device = 'CPU'
scene.cycles.samples = 10
scene.cycles.max_bounces = 1
scene.cycles.use_denoising = False
scene.render.threads_mode = 'FIXED'
scene.render.threads = 4
scene.render.resolution_x,scene.render.resolution_y = W,H
scene.render.resolution_percentage = 100
scene.render.film_transparent = True
scene.view_settings.view_transform = 'Standard'
scene.render.image_settings.file_format = 'PNG'
scene.render.image_settings.color_mode = 'RGBA'
scene.render.image_settings.color_depth = '8'
scene.world = bpy.data.worlds.new('Twilight')
scene.world.use_nodes = True
ambient = scene.world.node_tree.nodes['Background']
ambient.inputs[0].default_value = (.49,.62,.87,1)
ambient.inputs[1].default_value = .64
for direction, power, colour in [
        ((-4,-4,8),2.78,(1,.9,.74)), ((2,4,3.5),2.3,(.63,.87,1))]:
    sun = bpy.data.lights.new('Skylight','SUN')
    sun.energy, sun.color, sun.angle = power, colour, .09
    light = bpy.data.objects.new('Skylight',sun)
    light.rotation_euler = (-V(direction)).to_track_quat('-Z','Y').to_euler()
    scene.collection.objects.link(light)
camera = bpy.data.cameras.new('Intelligence')
camera.type = 'ORTHO'
scene.camera = bpy.data.objects.new('Card',camera)
scene.collection.objects.link(scene.camera)
tilt = Matrix.Rotation(radians(48),3,'X')
scene.camera.rotation_euler = tilt.to_euler()

def shader(name, strength):
    material = bpy.data.materials.new(name)
    material.use_nodes = True
    pigment = material.node_tree.nodes.new('ShaderNodeVertexColor')
    pigment.layer_name = 'Pigment'
    surface = material.node_tree.nodes['Principled BSDF']
    surface.inputs['Roughness'].default_value=.81
    material.node_tree.links.new(pigment.outputs[0],surface.inputs['Base Color'])
    if strength:
        material.node_tree.links.new(pigment.outputs[0],surface.inputs['Emission Color'])
        surface.inputs['Emission Strength'].default_value=strength
    return material

paint, lamps = shader('Rock and steel',0),shader('Glowing ore',1.55)
steel='698196'
iron='344254'
rust='a14928'
copper='c07642'
gold='f7b041'
amber='ff8127'
cream='fff0cb'
yellow='ffd03a'
blue='34dbff'
aqua='50ffff'
ink='192432'
red='d5392b'
snow='dafaff'
ice='67badf'
hot='ff4b10'
lime='bcec36'
lit={hot,amber,blue,aqua,lime,'ffe361','ffb322','34ffff'}
profiles=[
    ['322635','56414a','7c5b50','ac7957','b1896c','d5af76'],
    ['152741','224966','437ba0','76c4de','bde8f4','f2faff'],
    ['382e32','634628','8f7332','ba9140','dab149','f5e587'],
    ['231f32','3a2d43','674049','80524b','4a3b45','8e675d']]
biomes=[0,0,1,2,2,3,0,1,1,3,3]
points, faces, pigments = [],[],[]

def face(values, tone):
    start=len(points)
    points.extend(tuple(v) for v in values)
    faces.append(tuple(range(start,len(points))))
    pigments.append(tone)

def band(a,b,tone):
    for i in range(len(a)):
        j=(i+1)%len(a)
        face((a[i],a[j],b[j],b[i]),tone)

def solid(x,y,z,w,d,h,tone,n=4,shrink=1,angle=0,shift=(0,0)):
    outline=[(-.5,-.5),(.5,-.5),(.5,.5),(-.5,.5)] if n==4 else [
        (.5*cos(2*pi*i/n),.5*sin(2*pi*i/n)) for i in range(n)]
    c,s=cos(angle),sin(angle)
    foot=[(u*w*c-v*d*s,u*w*s+v*d*c) for u,v in outline]
    a=[(x+u,y+v,z) for u,v in foot]
    b=[(x+shrink*u+shift[0],y+shrink*v+shift[1],z+h) for u,v in foot]
    band(a,b,tone)
    face(b,tone)
    face(a[::-1],tone)

def beam(a,b,r,tone):
    a,b=V(a),V(b)
    axis=(b-a).normalized()
    u=axis.cross(V((0,0,1)) if abs(axis.z)<.97 else V((1,0,0))).normalized()*r
    v=axis.cross(u)
    sides=[u,v,-u,-v]
    p,q=[a+w for w in sides],[b+w for w in sides]
    band(p,q,tone)
    face(p[::-1],tone)
    face(q,tone)

@lru_cache(None)
def read_asset(name):
    path=next((folder/(name+'.bytes') for folder in LIBRARY if (folder/(name+'.bytes')).is_file()),None)
    if not path: raise FileNotFoundError(name+'.bytes')
    data=path.read_bytes()
    nv,ni=unpack_from('<ii',data)
    if len(data)!=8+28*nv+ni*4 or ni%3: raise ValueError(name)
    xyz=[];normals=[];colours=[]
    for a,b,c,nx,ny,nz,r,g,t,_ in iter_unpack('<6f4B',data[8:8+28*nv]):
        xyz.append(V((a,c,b)))
        normals.append(V((nx,nz,ny)))
        colours.append(bytes([r,g,t]).hex())
    triangles=[]
    for i,j,k in iter_unpack('<3i',data[8+28*nv:]):
        if (xyz[j]-xyz[i]).cross(xyz[k]-xyz[i]).dot(normals[i])<0: j,k=k,j
        triangles.append((i,j,k,colours[i]))
    return xyz,triangles

def model(name,x,y,z,size,yaw=25):
    mesh,triangles=read_asset(name)
    matrix=Matrix.Rotation(radians(yaw),3,'Z')
    origin=V((x,y,z))
    transformed=[origin+matrix@v*size for v in mesh]
    for i,j,k,c in triangles: face((transformed[i],transformed[j],transformed[k]),c)

def shelf(x,y,z,w,d,height,palette,rng,n=22):
    base=[]
    for i in range(n):
        angle=2*pi*(i+.32)/n
        a,b=cos(angle),sin(angle)
        radius=rng.uniform(.94,1.055)
        base.append((w/2*radius*a*abs(a)**(-.24),d/2*radius*b*abs(b)**(-.24)))
    layers=[]
    for t,scale in [(0,.77),(.44,.92),(.79,1), (1,.95)]:
        layer=[]
        for u,v in base:
            bias=1 if t==1 else rng.uniform(.96,1.05)
            zz=z+height*t+(0 if t==1 else rng.uniform(-.12,.12)*height)
            layer.append((x+u*scale*bias,y+v*scale*bias,zz))
        layers.append(layer)
    for h in range(3):
        a,b=layers[h:h+2]
        for i in range(n):
            j=(i+1)%n
            face([a[i],a[j],b[j]],rng.choice(palette[h:h+2]))
            face([b[j],b[i],a[i]],rng.choice(palette[h:h+2]))
    face(layers[0][::-1],palette[0])
    face(layers[-1],palette[4])

def boulders(x,y,z,k,palette,rng,peak=False):
    for i in range(9):
        a=i*2.4; r=sqrt(i)*k*.31
        xx,yy=x+cos(a)*r,y+sin(a)*r
        s=k*rng.uniform(.63,1.12)
        h=(k-r*.65)*rng.uniform(1.1,1.8)*(1.7 if peak else 1)
        solid(xx,yy,z-.05,s,s*.96,h,palette[2+i%2],6,.68,a)
        solid(xx,yy,z+h-.08,s*.74,s*.71,h*.54,palette[5],6,.22 if peak else .65,a)

def road(x,y,z,w,d,angle=0):
    solid(x,y,z,w,d,.12,iron,angle=angle)
    for s in (-1,1):
        delta=(d*.5-.16)*s
        solid(x-sin(angle)*delta,y+cos(angle)*delta,z+.123,w,.085,.03,gold,angle=angle)
    for i in range(int(w/1.35)):
        delta=i*1.35-w*.5+.7
        solid(x+cos(angle)*delta,y+sin(angle)*delta,z+.125,.6,.09,.03,cream,angle=angle)

def shard(x,y,z,height,tone):
    for i in range(7):
        phi=i*pi*2/7
        r=.36*height*(i>0)
        xx,yy=x+r*cos(phi),y+r*sin(phi)
        w=height*(.37 if not i else .25)
        h=height*(1 if not i else .62+.1*(i%3))
        shift=(r*cos(phi)*.38,r*sin(phi)*.38)
        solid(xx,yy,z,w,w,h*.75,tone,5,.91,phi,shift)
        solid(xx+shift[0],yy+shift[1],z+h*.75,w*.91,w*.91,h*.25,cream if i%3==0 else tone,5,.055,phi)

def vent(x,y,z,w,h):
    solid(x,y,z,w,w,h,iron,10,.87)
    for step in (.1,.54,.93):
        solid(x,y,z+step*h,w*1.06,w*1.06,.16,copper,10)
    solid(x,y,z+h,w*.85,w*.85,.09,ink,10)
    solid(x,y,z+h+.1,w*.66,w*.66,.07,hot,10)
    for i in range(6):
        a=i*pi/3
        solid(x+w*.48*cos(a),y+w*.48*sin(a),z+h*.22,.13,.14,h*.26,amber,6)

def cargo(x,y,z,tone):
    solid(x,y,z,1.6,.86,.78,tone)
    for u in (-.65,0,.65):
        solid(x+u,y,z-.02,.095,.92,.83,iron)

def beacon(x,y,z,h,signal=amber):
    solid(x,y,z,.95,.95,.3,iron,8)
    solid(x,y,z+.3,.43,.43,h-.3,steel,8,.6)
    solid(x,y,z+h-.3,.66,.66,.25,ink,8)
    solid(x,y,z+h-.05,.45,.45,.32,signal,8)

def belt(x,y,z,h,colour=amber):
    for ax in (-1,1):
        for ay in (-1,1):
            beam((x+ax*1.32,y+ay*1.02,z),(x+ax*.64,y+ay*.46,z+h),.21,iron)
        beam((x-ax*1.32,y-1.02,z),(x+ax*.64,y-.46,z+h),.098,steel)
    solid(x,y,z+h-.3,2.1,1.4,.32,gold)
    solid(x,y,z+h,.61,.72,.78,colour,6)
    solid(x,y,z+h+.43,3.8,.38,.29,iron)
    solid(x-1.55,y,z+h+.38,.7,.52,.55,gold)
    beam((x+1.7,y,z+h+.5),(x+1.7,y,z+h*.5),.045,steel)
    solid(x+1.7,y,z+h*.5-.28,.63,.63,.52,colour,6)

def terrain(idx,alternate):
    rng=Random(23511+idx)
    biome=biomes[idx]
    p=profiles[biome]
    shelf(0,0,-2.2,20.3,8.6,2.2,p,rng,30)
    # Chipped material along the lip ties plateaus to the stone cross-section.
    for i in range(45):
        a=rng.random()*2*pi; u,v=cos(a),sin(a)
        x=9*u*abs(u)**(-.23);y=3.72*v*abs(v)**(-.23)
        w=rng.uniform(.13,.51)
        solid(x,y,-.095,w,w*.9,rng.uniform(.13,.43),rng.choice(p[2:]),5,.57,a)
    if idx==0:  # Dockyard and elevated cargo hooks
        road(0,-1.78,.01,15,2.2)
        model('city_o6' if alternate else 'city_s6',.75,.34,.18,.91,196 if alternate else 16)
        belt(-5,.4,0,3.1,amber if alternate else blue)
        for i in range(3): cargo(-6.35+i*1.78,-1.79,.16,(red,cream,steel)[i])
        model('city_o7' if alternate else 'city_s7',5.66,.49,.06,.51,162 if alternate else -18)
        beacon(7.3,-1.2,.03,2.3,amber if alternate else blue)
        boulders(-7,1.11,0,1,p,rng)
    elif idx==1: # Foundry in the split
        boulders(-7,.72,0,1.4,p,rng)
        boulders(7.25,.63,0,1.05,p,rng)
        vent(-4,.83,0,1.94,4.52)
        vent(-2.35,1.66,0,1.36,3.5)
        model('ob6',.78,.21,.1,1.05,19)
        model('stack',4.63,.17,0,.67,-20)
        road(0,-2.36,.01,13,1.29)
        for x in (-4.5,-2.65,4.31):cargo(x,-2.25,.18,copper)
        for i in (-1,1):
            beam((-4,.81+i*.34,1.9),(-.72,.81+i*.34,1.9),.18,copper)
    elif idx==2: # Aurora ice mine
        boulders(-6.1,1,0,1.52,p,rng,True)
        boulders(6.4,1.48,0,1.48,p,rng)
        solid(0,-.46,0,7,5,.09,'284268',10)
        solid(0,-.46,.1,5,3.6,.05,'24609a',10)
        belt(-1.8,.75,.04,4.2,amber)
        model('sb1',2.77,.04,.18,.94,-17)
        model('ore',-5.3,-1.54,.05,1.12)
        model('ore',6.3,-1.72,.05,.72)
        shard(-.1,-1.85,.18,1.66,blue)
    elif idx==3: # Relay gate and divided causeway
        boulders(-6,1.4,0,1.38,p,rng,True)
        boulders(6.54,1.2,0,1.32,p,rng,True)
        angle=.155
        road(0,-.47,.02,17.94,2.7,angle)
        for x in (-2.23,2.23):
            solid(x,-.45,0,1.02,3.14,3.53,iron,6,.77)
            solid(x,-.45,3.45,1.47,2.42,.5,gold,6)
            solid(x,-1.63,1.05,.32,.36,1.89,blue)
            beacon(x,-.34,3.94,.73,amber)
        solid(0,-.72,3.27,5.13,1.06,.91,steel)
        solid(0,-1.26,3.55,3.05,.15,.26,blue)
        model('s6',-5,-1.23,.17,.63,90)
        model('o6',5.51,.35,.17,.58,-80)
        for i in range(4):beam((-3.27+i*.92,-2.2,.15),(-3.51+i*.92,-2.31,.85),.19,gold)
    elif idx==4: # Sulphur mesas and sparkling chimneys
        for x,y,k in [(-6.7,.2,1.27),(-3.6,.55,1.63),(0,1.56,1.98),(4.55,1.18,1.57),(7,.05,1.11)]:
            boulders(x,y,0,k,p,rng)
        solid(-1.22,-1.58,.01,6.7,3.7,.1,'758a26',12)
        solid(-1.22,-1.58,.13,5.68,2.92,.03,'bbdb39',12)
        shard(-3.6,-1.74,.16,2.51,yellow)
        shard(4.48,-1.23,.1,2.06,yellow)
        vent(1.36,-.69,0,1.93,3.2)
        for x in (-.98,1.45):shard(x,.48,2.4,1.99,lime)
    elif idx==5: # Smelting furnaces and molten channels
        for x in (-6.5,6.5): boulders(x,.95,0,1.38,p,rng)
        for x,h,w in [(-4.22,3.3,2.45),(0,5.25,3.47),(4.22,3.3,2.45)]:
            vent(x,.71,0,w,h)
            solid(x,-1.81,.06,1.24,3.53,.15,ink)
            solid(x,-1.87,.22,.83,3.47,.065,hot)
            solid(x,-1.91,.29,.36,2.80,.035,'ffb322')
            solid(x,.74-w*.49,.12,.86,.56,1.15,amber,6)
        for sign in (-1,1):
            beam((0,.6,2.32),(sign*4.23,.67,2.32),.26,rust)
            model('stack',sign*2.9,2.35,0,.62,sign*16)
    elif idx==6: # Old bastions guarding a shattered wall
        for sign in (-1,1):
            x=sign*4.89
            boulders(sign*7,.25,0,1.35,p,rng)
            solid(x,.32,.04,3.25,3.25,3.21,steel,8,.83)
            solid(x,.32,2.67,3.38,3.38,.41,iron,8)
            for j in range(8):
                a=j*pi/4
                solid(x+1.2*cos(a),.32+1.2*sin(a),3.1,.6,.65,.67,steel,angle=a)
            model('ruin',sign*2.68,-1.35,0,.81,-sign*8)
        road(0,-.45,.01,6.41,1.7,pi/2)
        model('sb3',0,.67,.16,1.05,0)
        model('rock',-6.7,-1.5,0,.72,12)
        for x in (-.88,.88):beacon(x,-2.15,0,1.62,amber)
    elif idx==7: # Polar landing strips and towers
        solid(0,-1.7,0,15.1,3.15,.1,'2e729c',8)
        boulders(-7,1.32,0,1.38,p,rng,True)
        boulders(6.57,1.45,0,1.38,p,rng,True)
        model('city_o6',-1.7,.3,.13,.95,-16)
        for i in range(3):cargo(3.89,-1.92+1.02*i,.17,(red,snow,gold)[i])
        solid(3.82,1.1,.01,1.75,1.75,3.9,steel,8,.7)
        solid(3.82,1.1,3.45,2.46,2.46,.71,'225986',8,1.1)
        solid(3.82,1.1,4.13,2.82,2.82,.41,snow,8,.79)
        beacon(3.82,1.1,4.41,1.33,amber)
        for x,y in [(-6,-1.92),(6,-1.57)]:shard(x,y,.05,1.49,ice)
    elif idx==8: # Terraced spillway
        for x in (-5.57,5.57):boulders(x,.22,.01,1.94,p,rng,True)
        for i in range(3):
            y=-1.46+i*1.69
            z=(i+1)*1.17
            shelf(.23,y,0,8-i*.58,3.35,z,p,rng,16)
            solid(.05,y,z+.013,3.12,3.3,.04,'398fbe')
            solid(.05,y-1.56,z-1.11,2.95,.26,1.16,blue)
            for j in (-1,1):
                solid(j*.91,y-1.73,z-.92,.23,.11,.93,snow)
        for x in (-7.13,7.13):shard(x,-1.26,0,2.49,blue)
    elif idx==9: # Volcanic cone
        for x in (-6,6):
            boulders(x,.22,0,1.31,p,rng)
            model('rock',x,-1.57,0,.71)
        solid(0,.33,0,10.61,7.37,4.91,p[1],12,.41)
        solid(0,.33,4.92,4.47,3.1,.22,p[3],12,.85)
        solid(0,.33,5.16,3.64,2.63,.045,hot,12)
        solid(.17,.33,5.21,2.7,1.81,.033,'ffe361',12)
        for a in (-2.67,-1.87,-1.12,-.31,.21):
            x,y=cos(a),sin(a)
            upper=(1.75*x, .33+1.24*y,5.18)
            middle=(3.8*x, .33+2.51*y,3.1)
            lower=(5.79*x,.33+3.83*y,.27)
            end=(7.3*x,.33+4.03*y,.17)
            for start,stop,r in [(upper,middle,.21),(middle,lower,.31),(lower,end,.37)]:
                beam(start,stop,r,hot)
                beam(V(start)+V((0,-.1,.09)),V(stop)+V((0,-.1,.09)),r*.58,amber)
    else: # Crown citadel
        for x in (-6.44,6.44): boulders(x,.41,0,1.28,p,rng)
        for sign in (-1,1):
            model('sb3' if alternate else 'ob3',sign*4.67,.14,.1,.74,sign*-18+180)
            x=sign*3.27
            solid(x,1.8,.01,1.8,1.81,4.31,cream if alternate else ink,6,.61)
            solid(x,1.8,3.55,1.58,1.5,.35,gold,6)
            solid(x,1.8,4.31,1.17,1.17,1.73,'992039' if alternate else red,6,.05)
            beacon(x,-1.88,0,2.6,blue if alternate else amber)
        solid(0,0,0,7.57,6.91,.5,iron,8)
        model('city_s0' if alternate else 'city_o0',0,.31,.49,.89,172)
        for i in range(4): solid(0,-3.69+i*.34,.04,3.19,.37,.13*(i+1),gold if i==0 else steel)

def render(idx):
    points.clear();faces.clear();pigments.clear()
    terrain(*CARDS[idx])
    mesh=bpy.data.meshes.new('Province')
    mesh.from_pydata(points,[],faces)
    if mesh.validate(verbose=True): raise ValueError('Invalid geometry '+str(idx))
    mesh.materials.append(paint);mesh.materials.append(lamps)
    attr=mesh.color_attributes.new(name='Pigment',type='BYTE_COLOR',domain='CORNER')
    rgba={}
    for polygon,tone in zip(mesh.polygons,pigments):
        if tone not in rgba:rgba[tone]=tuple(v/255 for v in bytes.fromhex(tone))+(1,)
        polygon.material_index=int(tone in lit)
        for loop in polygon.loop_indices:attr.data[loop].color_srgb=rgba[tone]
    mesh.update()
    obj=bpy.data.objects.new('Province '+str(idx),mesh)
    scene.collection.objects.link(obj)
    view=tilt.inverted()
    positions=[view@V(point) for point in points]
    bounds=[(min(p[k] for p in positions),max(p[k] for p in positions)) for k in range(3)]
    camera.ortho_scale=max(bounds[0][1]-bounds[0][0],(bounds[1][1]-bounds[1][0])*W/H)/.917
    scene.camera.location=tilt@V([(a+b)/2 for a,b in bounds])+tilt@V((0,0,31))
    output=ROOT/f'Province{idx}.png'
    scene.render.filepath=str(output)
    bpy.ops.render.render(write_still=True)
    data=bpy.data.images.load(str(output),check_existing=False)
    assert tuple(data.size)==(W,H) and data.channels==4
    filled=[i for i,a in enumerate(data.pixels[:][3::4]) if a>0]
    x=[k%W for k in filled]
    y=[k//W for k in filled]
    margins=(min(x),W-1-max(x),min(y),H-1-max(y))
    assert min(margins)>6 and len(filled)>W*H*.32, margins
    print('VERIFIED',idx,output.name,'margins',margins,'coverage',round(len(filled)/(W*H),3),flush=True)
    bpy.data.images.remove(data)
    bpy.data.objects.remove(obj,do_unlink=True)
    bpy.data.meshes.remove(mesh)

for idx in TARGETS:
    if idx not in CARDS: raise ValueError(idx)
    render(idx)
