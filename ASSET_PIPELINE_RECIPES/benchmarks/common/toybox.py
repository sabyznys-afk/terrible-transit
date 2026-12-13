"""Shared Toybox Transit modelling kit (Documentation/ART_STYLE_BIBLE.md, DR-0005) for the benchmark assets.

Runs inside headless Blender (imported by a make.py).  Metres, Z up, front faces -Y (Unity +Z), pivot on the ground.
Every colour is one cell of one palette atlas, so an asset has at most three materials: toy, glass, glow.
No external models, textures or fonts.

Surfaces: every colour has a default surface family (surfaces.py); pass surface="..." on a part to override it.
Edges are softened with weighted normals.  Manifests carry category, glass opacity and LOD switch heights, which the
Unity builder reads, so a new asset needs no C#.

Use:
    import toybox as tb

    def build(m):                       # m is a tb.Model, called once per level of detail
        m.box((2.0, 0.3, 0.05), (0, 0, 1.0), "teal")               # size, centre
        m.cylinder(0.05, 2.4, (1, 0, 1.2), "slate", axis="Z")
        if m.lod == 0:
            m.box((0.1, 0.1, 0.1), (0, -0.2, 1.0), "yellow_hold")   # small detail, LOD0 only

    tb.produce("BM_BusStop", build, out_dir, report_dir,
               lods=(0, 1, 2), colliders=[((2.0, 1.0, 2.5), (0, 0, 1.25))], views=[...])
"""
import hashlib
import json
import math
import sys
from pathlib import Path

import bmesh
import bpy
from mathutils import Matrix, Vector

sys.path.append(str(Path(__file__).resolve().parents[3] / "Tools" / "AssetPipeline"))
from scrub_local_paths import scrub  # noqa: E402
sys.path.append(str(Path(__file__).resolve().parent))
import surfaces  # noqa: E402

# sRGB hex.  Bus colours are reserved for the company (bus, stops, signs); red means trouble.
PALETTE = {
    # company
    "teal": "#05757F", "amber": "#FAA614", "off_white": "#EDEDE5",
    # function
    "yellow_hold": "#F5BD0D", "red_trouble": "#D91F14",
    # world: lower saturation than characters
    "brick": "#B0604A", "brick_dark": "#8C4A39", "ochre": "#CFA05A", "stone": "#D9D0BC", "stone_dark": "#B5AB96",
    "slate": "#5C6675", "slate_dark": "#3E4654", "cream": "#EFE3C4", "sage": "#8FA985", "dusty_blue": "#7E97AE",
    "wood": "#9C6B43", "wood_dark": "#6F4A2F", "rubber": "#23252B", "metal": "#A7AFB8",
    "asphalt": "#4A4E57", "paving": "#B9B6AE", "kerb": "#D4D1C8", "soil": "#6B5140",
    "leaf": "#6FA34A", "leaf_dark": "#4E8038", "leaf_light": "#8FBF5C",
    "window": "#8FB6CF", "window_dark": "#4F708A", "window_lit": "#F7DFA0", "paper": "#F7F4EC", "ink": "#22303A",
    "glass": "#BFE0EA", "lamp": "#FFE9B0",
    # appended (never reorder: a colour's atlas cell is its position)
    "bread": "#D9A05B", "crust": "#A9682F", "dough": "#F0D6A0", "chocolate": "#5C3A2A", "icing_pink": "#E8A7B4",
    "berry": "#9E3D6B", "mint": "#A9D6C3", "terracotta": "#C8714F", "navy": "#34507A", "mustard": "#D9A92E",
    "plum": "#7B5A86", "flour": "#F3E9D2", "rose": "#C97B7B", "forest": "#3F6B4A", "petrol": "#3C6E82",
    "salmon": "#E2A07E", "butter": "#F4DE9A", "charcoal": "#33373F", "silver": "#C9D0D6",
}
# default surface family of a colour; anything not named here is painted toy ("matte")
FAMILY_OF = {
    "brick": "brick", "brick_dark": "brick", "stone": "stone", "stone_dark": "stone", "kerb": "concrete", "paving": "concrete",
    "asphalt": "asphalt", "wood": "wood", "wood_dark": "wood", "rubber": "rubber", "metal": "metal", "silver": "metal",
    "leaf": "vegetation", "leaf_dark": "vegetation", "leaf_light": "vegetation", "forest": "vegetation", "lamp": "lamp",
    "window_lit": "lamp", "cream": "paint_arch", "ochre": "paint_arch", "sage": "paint_arch", "dusty_blue": "paint_arch",
    "terracotta": "paint_arch", "salmon": "paint_arch", "butter": "paint_arch", "slate": "matte", "window": "plastic",
    "window_dark": "plastic", "teal": "paint_vehicle", "off_white": "matte",
}
COLOURS = list(PALETTE)
GRID, CELL = 8, 64                                # 8 x 8 cells of 64 px: a 512 px atlas
assert len(COLOURS) <= GRID * GRID
GLASS_ALPHA = 0.38


def srgb(name):
    h = PALETTE[name].lstrip("#")
    return tuple(int(h[i:i + 2], 16) / 255 for i in (0, 2, 4))


def uv_of(name):
    i = COLOURS.index(name)
    return ((i % GRID) + 0.5) / GRID, ((i // GRID) + 0.5) / GRID


def save_atlas(path):
    image = bpy.data.images.new("tt_toybox_palette", GRID * CELL, GRID * CELL, alpha=False)
    pixels = [0.5, 0.5, 0.5, 1.0] * (GRID * CELL) ** 2
    for index, name in enumerate(COLOURS):
        colour = srgb(name)
        for y in range((index // GRID) * CELL, (index // GRID + 1) * CELL):
            start = (y * GRID * CELL + (index % GRID) * CELL) * 4
            pixels[start:start + CELL * 4] = [*colour, 1.0] * CELL
    image.pixels = pixels
    image.filepath_raw = str(Path(path).resolve())
    image.file_format = "PNG"
    image.save()
    return image


def materials(atlas):
    made = {}
    for kind in ("toy", "glass", "glow"):
        mat = bpy.data.materials.new(f"tt_{kind}")
        mat.use_nodes = True
        nodes = mat.node_tree.nodes
        bsdf = next(n for n in nodes if n.type == "BSDF_PRINCIPLED")
        tex = nodes.new("ShaderNodeTexImage")
        tex.image, tex.interpolation = atlas, "Closest"
        mat.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
        bsdf.inputs["Roughness"].default_value = 0.08 if kind == "glass" else 0.75
        if kind == "glass":
            bsdf.inputs["Alpha"].default_value = GLASS_ALPHA
            if hasattr(mat, "blend_method"):
                mat.blend_method = "BLEND"
        if kind == "glow":
            mat.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Emission Color"])
            bsdf.inputs["Emission Strength"].default_value = 1.0
        made[kind] = mat
    return made


class Model:
    """Collects bevelled parts.  lod 0 bevels and rounds; higher lods use plain boxes and fewer segments."""

    def __init__(self, lod):
        self.lod = lod
        self.parts = []                          # (verts, faces, colour, kind, smooth, family)
        self.smallest = 1e9                      # thinnest box or cylinder asked for, for the 3 cm rule

    def segments(self, full):
        return full if self.lod == 0 else max(5, full // 2) if self.lod == 1 else max(4, full // 3)

    def add(self, bm, colour, kind="toy", smooth=False, surface=None):
        assert colour in PALETTE, "unknown palette colour " + colour
        family = surface or ("lamp" if kind == "glow" else FAMILY_OF.get(colour, "matte"))
        assert family in surfaces.FAMILY, "unknown surface family " + family
        bm.verts.index_update()
        verts = [v.co.copy() for v in bm.verts]
        faces = [[v.index for v in f.verts] for f in bm.faces]
        self.parts.append((verts, faces, colour, kind, smooth, family))
        bm.free()

    def box(self, size, centre, colour, bevel=0.02, kind="toy", yaw=0.0, pitch=0.0, roll=0.0, segments=1, surface=None):
        self.smallest = min(self.smallest, *size)
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1.0)
        for v in bm.verts:
            v.co = Vector((v.co.x * size[0], v.co.y * size[1], v.co.z * size[2]))
        if bevel and self.lod == 0:
            bmesh.ops.bevel(bm, geom=list(bm.edges), offset=min(bevel, 0.35 * min(size)), segments=segments,
                            affect="EDGES", profile=0.5)
        rot = (Matrix.Rotation(math.radians(yaw), 4, "Z") @ Matrix.Rotation(math.radians(pitch), 4, "X")
               @ Matrix.Rotation(math.radians(roll), 4, "Y"))
        bmesh.ops.transform(bm, matrix=Matrix.Translation(Vector(centre)) @ rot, verts=bm.verts)
        self.add(bm, colour, kind, surface=surface)

    def cylinder(self, radius, length, centre, colour, axis="Z", segments=12, radius_top=None, bevel=0.012, kind="toy",
                 surface=None):
        self.smallest = min(self.smallest, radius * 2, length)
        bm = bmesh.new()
        bmesh.ops.create_cone(bm, cap_ends=True, segments=self.segments(segments), radius1=radius,
                              radius2=radius if radius_top is None else radius_top, depth=length)
        if bevel and self.lod == 0:
            rims = [e for e in bm.edges if len(e.link_faces) == 2 and e.calc_face_angle(0) > math.radians(60)]
            bmesh.ops.bevel(bm, geom=rims, offset=min(bevel, 0.35 * radius), segments=1, affect="EDGES", profile=0.5)
        rot = Matrix.Rotation(math.radians(90), 4, "Y") if axis == "X" else \
            Matrix.Rotation(math.radians(90), 4, "X") if axis == "Y" else Matrix()
        bmesh.ops.transform(bm, matrix=Matrix.Translation(Vector(centre)) @ rot, verts=bm.verts)
        self.add(bm, colour, kind, smooth=segments >= 10, surface=surface)

    def ball(self, radii, centre, colour, segments=12, rings=8, kind="toy", surface=None):
        bm = bmesh.new()
        bmesh.ops.create_uvsphere(bm, u_segments=self.segments(segments), v_segments=max(4, self.segments(rings)), radius=1.0)
        for v in bm.verts:
            v.co = Vector(centre) + Vector((v.co.x * radii[0], v.co.y * radii[1], v.co.z * radii[2]))
        self.add(bm, colour, kind, smooth=True, surface=surface)

    def prism(self, profile, depth, centre, colour, axis="Y", bevel=0.02, kind="toy", surface=None):
        """A 2-D (x, z) profile, counter-clockwise, extruded `depth` along Y (roofs, awnings, gables, wedges)."""
        bm = bmesh.new()
        front = [bm.verts.new((x, -depth / 2, z)) for x, z in profile]
        back = [bm.verts.new((x, depth / 2, z)) for x, z in profile]
        bm.faces.new(front)
        bm.faces.new(list(reversed(back)))
        n = len(profile)
        for i in range(n):
            bm.faces.new((front[i], back[i], back[(i + 1) % n], front[(i + 1) % n]))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        if bevel and self.lod == 0:
            bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, segments=1, affect="EDGES", profile=0.5)
        rot = Matrix.Rotation(math.radians(90), 4, "Z") if axis == "X" else Matrix()
        bmesh.ops.transform(bm, matrix=Matrix.Translation(Vector(centre)) @ rot, verts=bm.verts)
        self.add(bm, colour, kind, surface=surface)

    def stroke_text(self, text, height, origin, colour, stroke=0.035, depth=0.03):
        """Our own box-stroke capitals on the -Y face (the style bible forbids engine fonts in shipped art)."""
        glyphs = {
            "A": "00-04 04-24 24-20 02-22", "B": "00-04 04-14 14-23 23-12 12-02 12-21 21-10 10-00", "C": "24-04 04-00 00-20",
            "D": "00-04 04-14 14-23 23-21 21-10 10-00", "E": "24-04 04-00 00-20 02-12", "H": "00-04 20-24 02-22",
            "I": "10-14 00-20 04-24", "L": "04-00 00-20", "M": "00-04 04-12 12-24 24-20", "N": "00-04 04-20 20-24",
            "O": "00-04 04-24 24-20 20-00", "P": "00-04 04-24 24-22 22-02", "R": "00-04 04-24 24-22 22-02 12-20",
            "S": "24-04 04-02 02-22 22-20 20-00", "T": "04-24 14-10", "U": "04-00 00-20 20-24", "Y": "04-12 24-12 12-10",
            "K": "00-04 02-24 02-20", "F": "00-04 04-24 02-12", "G": "24-04 04-00 00-20 20-22 22-12",
        }
        x = origin[0]
        unit = height / 4
        width = 2 * unit
        for ch in text.upper():
            for seg in glyphs.get(ch, "").split():
                a, b = seg.split("-")
                ax, az, bx, bz = int(a[0]) * unit, int(a[1]) * unit, int(b[0]) * unit, int(b[1]) * unit
                length = math.hypot(bx - ax, bz - az)
                angle = math.degrees(math.atan2(bz - az, bx - ax))
                self.box((length + stroke, depth, stroke), (x + (ax + bx) / 2, origin[1], origin[2] + (az + bz) / 2),
                         colour, bevel=0, roll=-angle)
            x += width + stroke * 2 if ch != " " else width
        return x - origin[0]

    def triangles(self):
        return sum(len(f) - 2 for part in self.parts for f in part[1])


def mesh_object(name, model, mats):
    verts, faces, face_uv, face_mat, face_smooth, face_family = [], [], [], [], [], []
    order = ["toy", "glass", "glow"]
    used = [k for k in order if any(p[3] == k for p in model.parts)]
    for part_verts, part_faces, colour, kind, smooth, family in model.parts:
        base = len(verts)
        verts += part_verts
        for f in part_faces:
            faces.append([base + i for i in f])
            face_uv.append(uv_of(colour))
            face_mat.append(used.index(kind))
            face_smooth.append(smooth)
            face_family.append(family)
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, [], faces)
    for kind in used:
        mesh.materials.append(mats[kind])
    uv = mesh.uv_layers.new(name="UVMap")
    for poly in mesh.polygons:
        poly.material_index = face_mat[poly.index]
        poly.use_smooth = face_smooth[poly.index]
        for loop in poly.loop_indices:
            uv.data[loop].uv = face_uv[poly.index]
    surfaces.set_family(mesh, face_family)
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    if model.lod < 2:
        surfaces.soften(obj)
    return obj


def export_fbx(path, objects):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objects:
        o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=str(Path(path).resolve()), use_selection=True, object_types={"ARMATURE", "MESH", "EMPTY"},
                             apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", bake_space_transform=False,
                             add_leaf_bones=False, bake_anim=False, mesh_smooth_type="FACE", path_mode="STRIP")
    Path(path).write_bytes(scrub(Path(path).read_bytes())[0])      # the exporter still writes absolute texture paths


def export_glb(path, objects):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objects:
        o.select_set(True)
    bpy.ops.export_scene.gltf(filepath=str(Path(path).resolve()), export_format="GLB", use_selection=True, export_apply=True)


def studio():
    """Warm sun, bright sky ambient and a ground plane, close to the style bible's lighting, for review renders only."""
    scene = bpy.context.scene
    for wanted in ("BLENDER_EEVEE_NEXT", "BLENDER_EEVEE", "CYCLES"):
        try:
            scene.render.engine = wanted
            break
        except TypeError:
            continue
    scene.view_settings.view_transform = "Standard"
    world = bpy.data.worlds.new("tt_sky")
    world.use_nodes = True
    background = next(n for n in world.node_tree.nodes if n.type == "BACKGROUND")
    background.inputs["Color"].default_value = (0.42, 0.58, 0.80, 1.0)
    background.inputs["Strength"].default_value = 0.75
    scene.world = world
    sun_data = bpy.data.lights.new("sun", "SUN")
    sun_data.energy, sun_data.color, sun_data.angle = 3.2, (1.0, 0.93, 0.82), math.radians(2)
    sun = bpy.data.objects.new("sun", sun_data)
    sun.rotation_euler = (math.radians(45), 0, math.radians(35))
    scene.collection.objects.link(sun)
    ground_mesh = bpy.data.meshes.new("ground")
    ground_mesh.from_pydata([(-60, -60, -0.001), (60, -60, -0.001), (60, 60, -0.001), (-60, 60, -0.001)], [], [(0, 1, 2, 3)])
    ground_mat = bpy.data.materials.new("review_ground")
    ground_mat.use_nodes = True
    next(n for n in ground_mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Base Color"].default_value = (0.36, 0.35, 0.33, 1)
    ground_mesh.materials.append(ground_mat)
    scene.collection.objects.link(bpy.data.objects.new("ground", ground_mesh))


def render(path, position, target, lens=50, size=(1280, 800), ortho=None):
    scene = bpy.context.scene
    data = bpy.data.cameras.new("cam")
    data.lens = lens
    if ortho:
        data.type, data.ortho_scale = "ORTHO", ortho
    cam = bpy.data.objects.new("cam", data)
    cam.location = Vector(position)
    cam.rotation_euler = (Vector(target) - Vector(position)).to_track_quat("-Z", "Y").to_euler()
    scene.collection.objects.link(cam)
    scene.camera = cam
    scene.render.resolution_x, scene.render.resolution_y = size
    scene.render.filepath = str(Path(path).resolve())
    bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(cam, do_unlink=True)


def sha256(path):
    return hashlib.sha256(Path(path).read_bytes()).hexdigest()


def produce(name, build, out_dir, report_dir, lods=(0, 1, 2), colliders=(), views=(), extra=None,
            category="prop", glass_alpha=GLASS_ALPHA, lod_heights=(0.25, 0.09, 0.01)):
    """Build every LOD, export FBX (with UCX_ boxes) and GLB, save the atlas, render review views, write report + manifest.

    colliders: [(size, centre)] boxes.  views: [(file_stem, camera_position, target, lens)].
    category: building | prop | vegetation | vehicle | road | character (picks the triangle and material budget).
    lod_heights: screen-height fractions below which LOD1, LOD2 and nothing are shown.
    """
    out_dir, report_dir = Path(out_dir), Path(report_dir)
    out_dir.mkdir(parents=True, exist_ok=True)
    report_dir.mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    atlas = save_atlas(out_dir / "tt_toybox_palette.png")
    mats = materials(atlas)
    objects, levels, smallest = [], {}, 1e9
    for lod in lods:
        model = Model(lod)
        build(model)
        obj = mesh_object(name if lod == 0 else f"{name}_LOD{lod}", model, mats)
        objects.append(obj)
        levels[f"LOD{lod}"] = model.triangles()
        if lod == 0:
            smallest = model.smallest
    hulls = []
    for i, (size, centre) in enumerate(colliders):
        model = Model(2)
        model.box(size, centre, "slate", bevel=0)
        hull = mesh_object(f"UCX_{name}_{i:02d}", model, mats)
        hulls.append(hull)
    export_fbx(out_dir / f"{name}.fbx", objects + hulls)
    export_glb(report_dir / f"{name}_LOD0.glb", objects[:1])
    for o in objects[1:] + hulls:
        o.hide_render = True
    corners = [objects[0].matrix_world @ Vector(c) for c in objects[0].bound_box]
    low = [round(min(c[i] for c in corners), 4) for i in range(3)]
    high = [round(max(c[i] for c in corners), 4) for i in range(3)]
    studio()
    for stem, position, target, lens in views:
        render(report_dir / f"{stem}.png", position, target, lens)
    report = {"asset": name, "blender": bpy.app.version_string, "triangles": levels,
              "materials": [m.name for m in objects[0].data.materials], "bounds_zup_m": {"min": low, "max": high},
              "colliders": len(hulls), "thinnest_part_m": round(smallest, 4)}
    report.update(extra or {})
    (report_dir / "report.json").write_text(json.dumps(report, indent=1) + "\n", encoding="utf-8")
    files = [out_dir / f"{name}.fbx", out_dir / "tt_toybox_palette.png"]
    manifest = {"asset": name, "stage": "benchmark candidate: not production until the owner approves it", "units": "metres",
                "files": [{"file": f.name, "bytes": f.stat().st_size, "sha256": sha256(f)} for f in files],
                "triangles": levels, "materials": report["materials"],
                "category": category, "glass_alpha": glass_alpha, "lod_screen_heights": list(lod_heights),
                "colliders": len(hulls), "bounds_zup_m": report["bounds_zup_m"],
                "provenance": "Generated by a script in ASSET_PIPELINE_RECIPES/benchmarks with Blender. "
                              "No external models, textures, fonts or AI generation."}
    (out_dir / "manifest.json").write_text(json.dumps(manifest, indent=1) + "\n", encoding="utf-8")
    print("TT_REPORT " + json.dumps(report))
    return report
