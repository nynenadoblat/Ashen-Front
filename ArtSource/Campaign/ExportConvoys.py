"""Build the three mobile meshes in the directory of this script.

blender -b --factory-startup --python-exit-code 2 --python ExportConvoys.py
"""
from pathlib import Path
from runpy import run_path
from struct import pack

import bpy
from mathutils import Vector

HERE = Path(__file__).resolve().parent
WIDTH, LENGTH = 2.7, 5.2


def encode(mesh):
    # Preserve circular tyres in side view and keep the pivot at the floor.
    bounds = [(min(v.co[i] for v in mesh.vertices), max(v.co[i] for v in mesh.vertices))
              for i in range(3)]
    (left, right), (rear, front), (floor, _) = bounds
    center = Vector(((left + right) / 2, (front + rear) / 2, floor))
    sx, sy = WIDTH / (right - left), LENGTH / (front - rear)
    points = [Vector((x * sx, y * sy, z * sy))
              for x, y, z in (v.co - center for v in mesh.vertices)]
    paint = mesh.color_attributes['Pigment']
    motion = mesh.attributes['Motion']
    if paint.domain != 'CORNER' or motion.domain != 'FACE':
        raise ValueError('Missing colour or motion data in ' + mesh.name)
    lookup, indices = {}, []
    mesh.calc_loop_triangles()
    for tri in mesh.loop_triangles:
        a, b, c = (points[i] for i in tri.vertices)
        normal = (b - a).cross(c - a)
        if normal.length < 1e-8:
            raise ValueError('Degenerate triangle in ' + mesh.name)
        normal.normalize()
        n = tuple(round(normal[k], 5) for k in (0, 2, 1))
        group = motion.data[tri.polygon_index].value
        # Unity uses Y up and +Z forward. Reverse winding after swapping axes.
        for i in (0, 2, 1):
            p = points[tri.vertices[i]]
            rgb = tuple(round(t * 255) for t in paint.data[tri.loops[i]].color_srgb[:3])
            key = (p.x, p.z, p.y, *n, *rgb, group)
            indices.append(lookup.setdefault(key, len(lookup)))
    if not lookup or len(lookup) > 65535:
        raise ValueError('Invalid mobile vertex count for ' + mesh.name)
    data = bytearray(pack('<ii', len(lookup), len(indices)))
    for record in lookup:
        data.extend(pack('<6f4B', *record))
    data.extend(pack('<%di' % len(indices), *indices))
    print(mesh.name, len(lookup), 'vertices,', len(indices) // 3, 'triangles')
    return data


if __name__ == '__main__':
    if not bpy.app.background:
        raise RuntimeError('Run from a separate Blender background process.')
    source = run_path(str(HERE / 'GeneratorRovers.py'), init_globals={'wheel_bolts': False})
    for index, kind in enumerate(('hound', 'hauler', 'bastion')):
        source[kind]()
        model = source['build']('convoy' + str(index))
        (HERE / (model.name + '.bytes')).write_bytes(encode(model.data))
