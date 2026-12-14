"""Create a Russian model sheet using the editable source models and Blender Cycles."""
from pathlib import Path
from math import radians
import bpy
from mathutils import Vector as V, Matrix

here=Path(__file__).resolve().parent
bpy.ops.wm.open_mainfile(filepath=str(here/'Ashen Front - Models.blend'))
scene=bpy.context.scene
source=bpy.data.collections['ASHEN FRONT | source models']
source.hide_render=True
models={o.name:o for o in source.objects}
scene.render.engine='CYCLES'
scene.cycles.device='CPU'
scene.cycles.samples=12
scene.cycles.use_adaptive_sampling=False
scene.cycles.max_bounces=0
scene.cycles.use_denoising=False
scene.render.threads_mode='FIXED'
scene.render.threads=2
scene.render.resolution_percentage=100
scene.render.resolution_x=2048
scene.render.resolution_y=1228
scene.render.image_settings.file_format='PNG'
scene.render.filepath=str(here/'roster.png')
scene.view_settings.view_transform='Standard'
camera=bpy.data.cameras.new('Plate')
camera.type='ORTHO'
camera.ortho_scale=20.48
scene.camera=bpy.data.objects.new('Plate',camera)
scene.collection.objects.link(scene.camera)
scene.camera.location=(0,0,24)
fonts={}
for n,filename in [('bold','segoeuib'),('regular','segoeui'),('display','segoeuib')]:
    fonts[n]=bpy.data.fonts.load('C:/Windows/Fonts/'+filename+'.ttf')
def lit(ident,color=None):
    mat=bpy.data.materials.get(ident)
    if mat: return mat
    mat=bpy.data.materials.new(ident)
    mat.use_nodes=True
    tree=mat.node_tree
    tree.nodes.clear()
    emit=tree.nodes.new('ShaderNodeEmission')
    if color:
        node=tree.nodes.new('ShaderNodeVertexColor')
        node.layer_name=color
        tree.links.new(node.outputs[0],emit.inputs['Color'])
    else:
        emit.inputs['Color'].default_value=(*(pow(t/255,2.2) for t in bytes.fromhex(ident)),1)
    tree.links.new(emit.outputs[0],tree.nodes.new('ShaderNodeOutputMaterial').inputs['Surface'])
    return mat

def place(data,x,y,z,color):
    obj=bpy.data.objects.new(data.name,data)
    obj.location=(x-10.24,6.14-y,z)
    scene.collection.objects.link(obj)
    data.materials.append(lit(color))
    return obj

def caption(text,x,y,size,color,font='regular',align='LEFT'):
    f=bpy.data.curves.new(text,'FONT')
    f.font=fonts[font]
    f.body=text
    f.size=size
    f.align_x=align
    f.align_y='CENTER'
    return place(f,x,y,7,color)
def block(x,y,w,h,color,z=0):
    m=bpy.data.meshes.new('silk')
    m.from_pydata([(0,0,0),(0,-h,0),(w,-h,0),(w,0,0)],[],[(0,1,2,3)])
    place(m,x,y,z,color)

ivory='f2eee4'; amber='efb869'; orange='ff6949'; blue='69dce7'; muted='91a5b6'
block(-1,-1,23,15,'101925',-1)
block(18.01,1.29,2.21,10.59,'172637',-.5)
block(.335,.323,.095,.621,amber)
caption('ASHEN FRONT',.645,.587,.729,ivory,'display')
caption('АРМИИ И ПОСТРОЙКИ',6.08,.631,.288,muted,'bold')
caption('ОКРУЖЕНИЕ',19.112,.646,.243,blue,'bold','CENTER')
block(.338,1.138,17.4,.023,'435366')
block(18.01,1.138,2.211,.023,blue)
for y in (3.853,6.534,9.212,11.892):
    block(.338,y,17.392,.012,'35465a')
for y,group,labels,color in (
    (2.601, 'БОЙЦЫ',('Святые','Сестры'),amber),
    (5.278, 'БОЙЦЫ',('Орки',),orange),
    (7.955, 'ПОСТРОЙКИ',('Святые','Сестры'),amber),
    (10.632, 'ПОСТРОЙКИ',('Орки',),orange)):
    block(.337,y-.497,.045,1.063,color)
    caption(group,.515,y-.329,.185,color,'bold')
    for i,t in enumerate(labels):
        caption(t,.515,y+.024+i*.342,.348,ivory,'display')
units=[['Послушница','Стражница','Паладин Ордена','Серафим','Ковчег','Архангел','Сборщик Ордена','Феррит'],
       ['Рубака','Громила','Железнозуб','Ревун','Крушитель','Исполин','Ломовоз','Базальт']]
base=['Штаб','Добыча','Казармы','Тяжёлые казармы','Завод','Научный центр','Тяжёлый завод']
names=units+[base+['Руины'],base+['Дымовые трубы']]
key=V((-.411,-.399,.819)).normalized()
fill=V((.563,.078,.774)).normalized()
rim=V((.683,.598,-.17)).normalized()
rows=[[p+str(i) for i in range(7)]+[end] for p,end in [('s','ore'),('o','rock'),('sb','ruin'),('ob','stack')]]
flat=lit('Lit','Lit')
for row,ids in enumerate(rows):
    for col,name in enumerate(ids):
        obj=models[name].copy()
        obj.data=obj.data.copy()
        data=obj.data
        data.materials.clear(); data.materials.append(flat)
        scene.collection.objects.link(obj)
        obj.location=(0,0,0)
        transform=Matrix.Rotation(radians(-69 if row<2 and col<3 else -55),3,'X') @ Matrix.Rotation(radians(147),3,'Z')
        pts=[transform @ v.co for v in data.vertices]
        ext=[(min(p[j] for p in pts),max(p[j] for p in pts)) for j in range(3)]
        k=min(1.971/(ext[0][1]-ext[0][0]),1.979/(ext[1][1]-ext[1][0]))
        if row<2 and col<3: k*=.887+.046*col
        tx,ty=(3.12+col*2.073 if col!=7 else 19.112),2.32+row*2.677
        obj.scale=(k,k,k)
        obj.rotation_euler=transform.to_euler()
        obj.location=(tx-10.24-k*sum(ext[0])*.5,6.14-ty-k*sum(ext[1])*.5,1.1-k*ext[2][0])
        light=data.color_attributes.new(name='Lit',type='FLOAT_COLOR',domain='CORNER')
        pigment=data.color_attributes['Pigment']
        for face in data.polygons:
            n=transform@face.normal
            a=max(0,n.dot(key))
            f=max(0,n.dot(fill))
            r=max(0,n.dot(rim))**3
            amp=(.246+.819*a+.245*f,.274+.758*a+.263*f,.363+.641*a+.281*f)
            for j in face.loop_indices:
                base=pigment.data[j].color
                co=data.vertices[data.loops[j].vertex_index].co
                high=co.z/max(.01,obj.data.vertices[0].co.z+4)
                light.data[j].color=(*(min(1.,base[t]*(amp[t]+.071*high)+r*(.136+t*.053)) for t in range(3)),1)
        caption(names[row][col],tx,ty+1.242,.253,ivory if col!=7 else blue,'regular','CENTER')
bpy.ops.render.render(write_still=True)
