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
