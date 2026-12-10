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


def tube(points, r):
    curve = bpy.data.curves.new('tube', 'CURVE')
    curve.dimensions, curve.bevel_depth, curve.bevel_resolution, curve.use_fill_caps = '3D', r, 4, True
    spline = curve.splines.new('POLY')
    spline.points.add(len(points) - 1)
    for p, co in zip(spline.points, points):
        p.co = (*co, 1)
    source = link('curve', curve)
    mesh = bpy.data.meshes.new_from_object(source.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bpy.data.objects.remove(source)
    return link('mesh', mesh)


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
steel = mat('steel', (0.171, 0.187, 0.214), 0.9, 0.35)
fabric = mat('fabric', (0.01, 0.033, 0.171), 0, 0.9)
plastic = mat('plastic', (0.004, 0.004, 0.004), 0, 0.6)
part('plate', steel, box((0.3, 0.3, 0.012), (0, 0, 0.006)))
part('pedestal', steel, cyl(0.035, 0.36, (0, 0, 0.192)))
part('bolts', steel, *[cyl(0.012, 0.008, (x, y, 0.016), 6) for x in (-0.12, 0.12) for y in (-0.12, 0.12)])
part('pan', fabric, box((0.44, 0.42, 0.07), (0, 0, 0.407), bevel=0.02))
part('back', fabric, box((0.44, 0.07, 0.55), (0, 0.215, 0.7), (-8, 0, 0), bevel=0.02))
part('handle', plastic, tube([(-0.16, 0.255, 0.93), (-0.16, 0.265, 1.02), (0.16, 0.265, 1.02), (0.16, 0.255, 0.93)], 0.014))
export()
