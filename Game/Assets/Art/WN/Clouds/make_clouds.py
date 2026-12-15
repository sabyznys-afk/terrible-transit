# Low-poly cloud set for Terrible Transit. Run: blender -b -P make_clouds.py
import bpy, bmesh, random, math, os
from mathutils import Vector
OUT = os.path.dirname(os.path.abspath(__file__))

def clear():
    bpy.ops.wm.read_factory_settings(use_empty=True)

def material():
    m = bpy.data.materials.new("TT_Cloud"); m.use_nodes = True; m.diffuse_color = (1.0, 0.973, 0.933, 1)
    b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    b.inputs["Base Color"].default_value = (1.0, 0.973, 0.933, 1)
    b.inputs["Roughness"].default_value = 1.0
    for k in ("Specular IOR Level", "Specular"):
        if k in b.inputs: b.inputs[k].default_value = 0.0
    return m

def cumulus(rng, puffs, width):
    bm = bmesh.new()
    for i in range(puffs):
        t = (i / max(1, puffs - 1)) - 0.5
        r = width * rng.uniform(0.2, 0.3) * (1.0 - 0.9 * abs(t) ** 2)
        c = Vector((t * width * 0.46 + rng.uniform(-3, 3), rng.uniform(-width * 0.12, width * 0.12), r * rng.uniform(0.55, 0.9)))
        bmesh.ops.create_icosphere(bm, subdivisions=1 if r < width * 0.15 else 2, radius=r,
                                   matrix=__import__("mathutils").Matrix.Translation(c) @ __import__("mathutils").Matrix.Diagonal((1.0, rng.uniform(0.8, 1.1), rng.uniform(0.7, 0.95), 1.0)))
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.01)
    return bm

def stratus(rng, width):
    bm = bmesh.new()
    n = 4
    for i in range(n):
        t = i / (n - 1) - 0.5
        r = width * 0.13 * (1 - 0.6 * abs(t * 2) ** 2)
        c = Vector((t * width * 0.8, rng.uniform(-3, 3), r * 0.35))
        bmesh.ops.create_icosphere(bm, subdivisions=2, radius=r,
            matrix=__import__("mathutils").Matrix.Translation(c) @ __import__("mathutils").Matrix.Diagonal((1.8, rng.uniform(0.6, 0.8), 0.3, 1.0)))
    return bm

def finish(bm, name, mat):
    # flatten the base: nothing below z=0, then merge and decimate by dissolving tiny faces
    for v in bm.verts: v.co.z = max(v.co.z, 0.0)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.05)
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    for p in me.polygons: p.use_smooth = False
    ob = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(ob)
    ob.data.materials.append(mat)
    # origin at the bottom centre
    xs = [v.co.x for v in me.vertices]; ys = [v.co.y for v in me.vertices]
    off = Vector(((max(xs) + min(xs)) / 2, (max(ys) + min(ys)) / 2, 0))
    for v in me.vertices: v.co -= off
    return ob

specs = [("cumulus", 4, 70, 11), ("cumulus", 5, 95, 23), ("cumulus", 3, 55, 37), ("cumulus", 6, 120, 41),
         ("cumulus", 4, 85, 59), ("cumulus", 5, 65, 71), ("stratus", 0, 110, 83), ("stratus", 0, 90, 97)]
report = []
for i, (kind, puffs, width, seed) in enumerate(specs, 1):
    clear(); mat = material(); rng = random.Random(seed)
    bm = cumulus(rng, puffs, width) if kind == "cumulus" else stratus(rng, width)
    name = "cloud_%02d" % i
    ob = finish(bm, name, mat)
    bpy.context.view_layer.objects.active = ob; ob.select_set(True)
    tris = len(ob.data.polygons)
    d = ob.dimensions
    report.append("%s %s tris=%d size=%.0fx%.0fx%.0f m" % (name, kind, tris, d.x, d.y, d.z))
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, name + ".fbx"), use_selection=True, apply_scale_options='FBX_SCALE_ALL',
                             bake_space_transform=True, axis_forward='-Z', axis_up='Y')
    bpy.ops.export_scene.gltf(filepath=os.path.join(OUT, name + ".glb"), use_selection=True, export_format='GLB', export_yup=True)
print("\n".join(report))
open(os.path.join(OUT, "REPORT.txt"), "w").write("\n".join(report))

# contact sheet: all eight in a row, flat Workbench render
clear(); mat = material(); x = 0
for i, (kind, puffs, width, seed) in enumerate(specs, 1):
    rng = random.Random(seed)
    bm = cumulus(rng, puffs, width) if kind == "cumulus" else stratus(rng, width)
    ob = finish(bm, "c%d" % i, mat); ob.location.x = x + width / 2; x += width + 25
cam = bpy.data.cameras.new("cam"); cam.type = 'ORTHO'; cam.ortho_scale = x * 1.04
co = bpy.data.objects.new("cam", cam); bpy.context.scene.collection.objects.link(co)
co.location = (x / 2, -400, 40); co.rotation_euler = (math.radians(90), 0, 0); bpy.context.scene.camera = co
sc = bpy.context.scene; sc.render.engine = 'BLENDER_WORKBENCH'
sc.display.shading.light = 'STUDIO'; sc.display.shading.color_type = 'MATERIAL'
sc.render.resolution_x = 2400; sc.render.resolution_y = 500
sc.world = bpy.data.worlds.new("w"); sc.world.color = (0.55, 0.75, 0.95)
sc.render.filepath = os.path.join(OUT, "contact_sheet.png"); bpy.ops.render.render(write_still=True)
