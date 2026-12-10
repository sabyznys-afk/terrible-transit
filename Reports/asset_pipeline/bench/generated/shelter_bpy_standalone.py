import bpy, bmesh, sys
from math import radians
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


def box(size, at=(0, 0, 0), rot=(0, 0, 0), bevel=0, segs=1, vertical=False):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1)
    bmesh.ops.scale(bm, vec=size, verts=bm.verts)
    if bevel:
        edges = [e for e in bm.edges if not vertical or abs(e.verts[0].co.z - e.verts[1].co.z) > 1e-6]
        bmesh.ops.bevel(bm, geom=edges, offset=bevel, segments=segs, affect='EDGES', profile=0.5)
    return place(from_bmesh(bm), at, rot)


def cyl(r, h, at=(0, 0, 0), segs=32, axis='z', r2=None):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, radius1=r, radius2=r if r2 is None else r2, depth=h, segments=segs)
    return place(from_bmesh(bm), at, {'x': (0, 90, 0), 'y': (90, 0, 0), 'z': (0, 0, 0)}[axis])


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
frame = mat('frame', (0.027, 0.033, 0.04), 0.8, 0.4)
glass = mat('glass', (0.448, 0.692, 0.787), 0, 0.05, 0.3)
part('posts', frame, *[box((0.08, 0.08, 2.4), (x, y, 1.2)) for x in (-1.5, 1.5) for y in (-0.7, 0.7)])
part('roof', frame, box((3.3, 1.7, 0.08), (0, 0, 2.44), bevel=0.1, segs=3, vertical=True))
part('rails', frame, *[box((2.92, 0.05, 0.06), (0, 0.7, z)) for z in (0.27, 2.23)])
part('back_glass', glass, box((2.92, 0.012, 1.9), (0, 0.7, 1.25)))
part('side_glass', glass, *[box((0.012, 1.32, 1.9), (x, 0, 1.25)) for x in (-1.5, 1.5)])
part('bench', mat('wood', (0.263, 0.1, 0.027), 0, 0.7), box((1.8, 0.35, 0.05), (0, 0.45, 0.475)))
part('bench_legs', frame, *[box((0.06, 0.3, 0.45), (x, 0.45, 0.225)) for x in (-0.75, 0.75)])
part('sign_pole', frame, cyl(0.04, 2.8, (1.9, -0.6, 1.4)))
part('sign', mat('sign_blue', (0.004, 0.051, 0.448), 0, 0.4), cyl(0.3, 0.04, (1.9, -0.6, 3.05), axis='y'))
part('board', mat('board', (0.828, 0.828, 0.748), 0, 0.6), box((0.6, 0.04, 0.8), (-1, 0.67, 1.4)))
shell = boolean(cyl(0.18, 0.7, (-1.85, -0.5, 0.36)), [cyl(0.165, 0.8, (-1.85, -0.5, 0.36))])
part('bin', frame, boolean(shell, [cyl(0.18, 0.02, (-1.85, -0.5, 0.01))], 'UNION'))
export()
