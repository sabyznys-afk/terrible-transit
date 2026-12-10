import bpy, bmesh, sys
from math import radians, cos, sin, pi
from mathutils import Matrix, Euler


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def mat(name, color, metallic=0.0, roughness=0.5, alpha=1.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    m.use_backface_culling = True
    inputs = m.node_tree.nodes['Principled BSDF'].inputs
    for key, value in (('Base Color', (*color, 1)), ('Metallic', metallic), ('Roughness', roughness), ('Alpha', alpha)):
        inputs[key].default_value = value
    if alpha < 1:
        m.surface_render_method = 'BLENDED'
    return m


def link(name, data):
    o = bpy.data.objects.new(name, data)
    bpy.context.collection.objects.link(o)
    return o


def from_bmesh(bm):
    me = bpy.data.meshes.new('mesh')
    bm.to_mesh(me)
    bm.free()
    return link('mesh', me)


def place(o, at=(0, 0, 0), rot=(0, 0, 0)):
    o.data.transform(Matrix.Translation(at) @ Euler([radians(a) for a in rot]).to_matrix().to_4x4())
    return o


def cyl(r, h, at=(0, 0, 0), segs=32, axis='z', r2=None):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, radius1=r, radius2=r if r2 is None else r2, depth=h, segments=segs)
    return place(from_bmesh(bm), at, {'x': (0, 90, 0), 'y': (90, 0, 0), 'z': (0, 0, 0)}[axis])


def revolve(profile, segs):
    bm = bmesh.new()
    rings = [[bm.verts.new((r * cos(2 * pi * i / segs), r * sin(2 * pi * i / segs), z)) for r, z in profile]
             for i in range(segs)]
    n = len(profile)
    for i in range(segs):
        a, b = rings[i], rings[(i + 1) % segs]
        for j in range(n):
            bm.faces.new((a[j], b[j], b[(j + 1) % n], a[(j + 1) % n]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return from_bmesh(bm)


def boolean(base, tools, operation='DIFFERENCE'):
    bpy.context.view_layer.objects.active = base
    for tool in tools:
        m = base.modifiers.new('b', 'BOOLEAN')
        m.object, m.operation, m.solver = tool, operation, 'EXACT'
        bpy.ops.object.modifier_apply(modifier=m.name)
        bpy.data.objects.remove(tool)
    return base


def part(name, material, *objects):
    o = objects[0]
    if len(objects) > 1:
        with bpy.context.temp_override(active_object=o, selected_editable_objects=list(objects)):
            bpy.ops.object.join()
    o.name = o.data.name = name
    o.data.materials.clear()
    o.data.materials.append(material)
    return o


def export():
    bpy.ops.export_scene.gltf(filepath=sys.argv[-1], export_format='GLB')


reset()


def ring(n, r, z):
    return [(r * cos(2 * pi * i / n), r * sin(2 * pi * i / n), z) for i in range(n)]


axle = (0, 90, 0)
tire = revolve([(0.29, -0.11), (0.31, -0.137), (0.44, -0.137), (0.48, -0.11), (0.48, 0.11), (0.44, 0.137),
                (0.31, 0.137), (0.29, 0.11)], 48)
part('tire', mat('rubber', (0.005, 0.005, 0.005), 0, 0.9), place(tire, rot=axle))
rim = boolean(cyl(0.29, 0.23, segs=48), [cyl(0.265, 0.3, segs=48)])
boolean(rim, [cyl(0.27, 0.02, (0, 0, 0.04), 48)], 'UNION')
boolean(rim, [cyl(0.11, 0.1, (0, 0, 0.04))]
        + [cyl(0.016, 0.1, p, 16) for p in ring(10, 0.145, 0.04)]
        + [cyl(0.04, 0.1, p, 24) for p in ring(8, 0.215, 0.04)])
part('rim', mat('aluminium', (0.448, 0.477, 0.507), 1, 0.35), place(rim, rot=axle))
part('hub', mat('steel', (0.1, 0.107, 0.119), 0.9, 0.45), place(cyl(0.108, 0.08, (0, 0, 0.07), r2=0.07), rot=axle))
part('nuts', mat('chrome', (0.692, 0.711, 0.748), 1, 0.15),
     *[place(cyl(0.022, 0.03, p, 6), rot=axle) for p in ring(10, 0.145, 0.065)])
export()
