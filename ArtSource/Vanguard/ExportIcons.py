"""Render transparent Canvas icons from the editable flagship library.

blender -b --factory-startup Flagships.blend --python-exit-code 2 --python ExportIcons.py
The source scene remains unchanged on disk.
"""
from pathlib import Path
from math import radians
import bpy
from mathutils import Vector, Matrix

ROOT=Path(__file__).resolve().parent
if Path(bpy.data.filepath).resolve()!=ROOT/'Flagships.blend':
    raise RuntimeError('Start Blender with the adjacent Flagships.blend as its input scene.')
scene=bpy.context.scene
models=[scene.objects[name] for name in ('aurora','thunder')]
scene.render.engine='CYCLES'
scene.cycles.device='CPU'
scene.cycles.samples=16
scene.cycles.max_bounces=1
scene.cycles.use_denoising=False
scene.render.threads_mode='FIXED'
scene.render.threads=3
scene.render.resolution_x=scene.render.resolution_y=300
scene.render.resolution_percentage=100
scene.render.film_transparent=True
settings=scene.render.image_settings
settings.file_format='PNG'
settings.color_mode='RGBA'
settings.color_depth='8'
scene.view_settings.view_transform='Standard'
scene.world=bpy.data.worlds.new('Overcast')
scene.world.use_nodes=True
world=scene.world.node_tree.nodes['Background']
world.inputs[0].default_value=(.486,.52,.63,1)
world.inputs[1].default_value=.89
for obj in scene.objects:
    obj.hide_render=True
for direction,power,colour in [((5,-2,7),2.71,(1,.91,.79)),((-3,4,4),1.86,(.75,.84,1))]:
    sun=bpy.data.lights.new('Sun','SUN')
    sun.energy=power
    sun.color=colour
    lamp=bpy.data.objects.new('Sun',sun)
    lamp.rotation_euler=(-Vector(direction)).to_track_quat('-Z','Y').to_euler()
    scene.collection.objects.link(lamp)
camera=bpy.data.cameras.new('Card')
camera.type='ORTHO'
scene.camera=bpy.data.objects.new('Camera',camera)
scene.camera.location=(0,0,16)
scene.collection.objects.link(scene.camera)
rotation=Matrix.Rotation(radians(-61),3,'X') @ Matrix.Rotation(radians(147),3,'Z')
for idx,obj in enumerate(models):
    points=[rotation @ v.co for v in obj.data.vertices]
    bounds=[(min(p[k] for p in points),max(p[k] for p in points)) for k in range(3)]
    camera.ortho_scale=max(b-a for a,b in bounds[:2])/.9
    obj.rotation_euler=rotation.to_euler()
    obj.location=-Vector([(a+b)/2 for a,b in bounds])
    obj.hide_render=False
    path=ROOT/f'Flagship{idx}.png'
    scene.render.filepath=str(path)
    bpy.ops.render.render(write_still=True)
    obj.hide_render=True

    # Inspect the rendered pixels without modifying the image.
    result=bpy.data.images.load(str(path),check_existing=False)
    assert tuple(result.size)==(300,300) and result.channels==4
    occupied=[i for i,alpha in enumerate(result.pixels[:][3::4]) if alpha>0]
    horizontal=[i%300 for i in occupied]
    vertical=[i//300 for i in occupied]
    margins=(min(horizontal),299-max(horizontal),min(vertical),299-max(vertical))
    assert 13<=min(margins)<=16, margins
    print('Verified RGBA',path.name,'transparent margins',margins,flush=True)
    bpy.data.images.remove(result)
