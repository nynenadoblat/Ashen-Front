"""Blender export after editing the source objects.

blender -b "Ashen Front - Models.blend" --python-exit-code 2 --python export_edits.py
By default output goes into Reexport. Original game meshes remain untouched.
"""
from pathlib import Path
import struct
import bpy

dest=Path(__file__).resolve().parent/'Reexport'
dest.mkdir(exist_ok=True)
library=bpy.data.collections['ASHEN FRONT | source models']
allowed={p+str(i) for p in ('s','o','sb','ob') for i in range(7)}|{'ore','rock','stack','ruin'}
if {o.name for o in library.objects}!=allowed:
    raise ValueError('The source library must contain exactly the 32 named objects.')

for obj in library.objects:
    mesh=obj.data
    color=mesh.color_attributes['Pigment']
    motion=mesh.attributes['Motion']
    if color.domain!='CORNER' or motion.domain!='FACE':
        raise ValueError('Expected per-corner Pigment and per-face Motion fields on '+obj.name)
    # Layout translation in the catalogue is deliberately independent of the gameplay pivot.
    orientation=obj.matrix_world.to_3x3()
    positions=[orientation@v.co for v in mesh.vertices]
    baseline=min(p.z for p in positions)
    for p in positions:
        p.z-=baseline
    if obj.modifiers:
        raise ValueError('Apply modifiers first on '+obj.name)
    if orientation.determinant()<=0:
        raise ValueError('Apply negative scales, fix normals and retry on '+obj.name)
    mesh.calc_loop_triangles()
    lookup={}
    indices=[]
    for tri in mesh.loop_triangles:
        a,b,c=[positions[i] for i in tri.vertices]
        n=(b-a).cross(c-a)
        if n.length<1e-8:
            raise ValueError('Zero area triangle on '+obj.name)
        n.normalize()
        normal=tuple(round(t,5) for t in (n.x,n.z,n.y))
        tag=motion.data[tri.polygon_index].value
        if tag not in (10,50,100,150,200,255):
            raise ValueError('Assign the Motion field to face '+str(tri.polygon_index)+' of '+obj.name)
        for corner in (0,2,1):
            p=positions[tri.vertices[corner]]
            rgb=tuple(round(k*255) for k in color.data[tri.loops[corner]].color_srgb[:3])
            key=(p.x,p.z,p.y,*normal,*rgb,tag)
            indices.append(lookup.setdefault(key,len(lookup)))
    if len(lookup)>65535:
        raise ValueError('Mobile vertex budget exceeded on '+obj.name)
    with (dest/(obj.name+'.bytes')).open('wb') as file:
        file.write(struct.pack('<ii',len(lookup),len(indices)))
        for key in lookup: file.write(struct.pack('<6f4B',*key))
        file.write(struct.pack('<%di'%len(indices),*indices))
print('Re-exported',len(library.objects),'models in',dest)
