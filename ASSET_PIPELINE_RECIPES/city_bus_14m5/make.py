"""Blender step of the city bus: model three levels of detail, bake occlusion into the palette UVs, add the colliders, export.

LOD0 and LOD1 pass through optimise.py (coplanar faces merged, buried faces removed); every mesh gets the "Surface" UV
layer of surfaces.py. Interior parts have no LOD2 mesh, because CityBus14Builder never shows them there.

blender --background --factory-startup --python-exit-code 1 --python make.py -- UCX.glb OUT_DIR REPORT_DIR
(run by build.py, which first makes UCX.glb from collision.sculta with Sculta and Hullyeah)
"""
import json
import math
import random
import re
import sys
from pathlib import Path

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))

import bpy
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

import kit
import layout
import optimise
import model_cabin
import model_damage
import model_outside
import model_party
import model_shell
import model_stations
import verify
from layout import AXLES, D, FINISH, FLOOR, HALF_W, LIFT, ROOF, V, WHEEL_R
sys.path.append(str(Path(__file__).resolve().parents[1] / "benchmarks" / "common"))
import surfaces  # noqa: E402

# parts whose shading is painted by a function of position instead of ray casts (big flat grids)
PAINTED = {"body_lower", "body_stripe", "body_upper", "body_window_band", "interior_lining", "floor", "glass_side_left",
           "glass_side_right", "glass_windscreen", "glass_rear", "body_skirt"}
# parts that stay at road height on a bus with a raised floor
ON_THE_ROAD = ("wheel_", "bumper_", "number_plate_", "front_grille", "rear_engine_grille", "headlight_", "tail_light_", "body_skirt",
               "damage_heavy_bumper", "damage_wrecked_bumper")
# the parts a bus's "inside" colours repaint
INSIDE_PAINTED = ("interior_lining", "floor", "wheel_housings", "grab_rails", "ceiling_lights")
AO_REACH, AO_STRENGTH = 0.20, 0.46


def part_names():
    names = ["body_lower", "body_stripe", "body_upper", "body_window_band", "interior_lining", "glass_side_right", "glass_side_left",
             "glass_windscreen", "glass_rear", "ramp_middle", "wheel_arch_trims", "bumper_front", "bumper_rear", "front_grille",
             "rear_engine_grille", "number_plate_front", "number_plate_rear", "headlight_left", "headlight_right", "tail_light_left",
             "tail_light_right", "destination_sign_front", "route_number_rear", "mirror_left", "mirror_right",
             "windscreen_wipers", "roof_guard_rails", "roof_hatch_rim", "roof_hatch_lid", "roof_luggage_rack", "roof_rack_rail",
             "roof_hvac_rear", "roof_pod_front", "floor", "wheel_housings", "door_sill_marks", "grab_rails", "ceiling_lights",
             "dashboard", "driver_seat", "driver_pedals", "control_Driver", "steering_column", "driver_partition", "navigator_desk",
             "control_Navigator", "fare_box", "control_Conductor", "entertainer_console", "control_Entertainer", "door_pedestal",
             "control_DoorOperator", "roof_access_ladder", "control_RoofOperator", "supervisor_desk", "control_Supervisor",
             "mechanic_panel", "control_Mechanic"]
    names += [f"door_{d['id']}_leaf_{leaf}" for d in D["doors"] for leaf in "ab"]
    names += [f"wheel_{a}{s}_{p}" for a in AXLES for s in "lr" for p in ("tyre", "rim")]
    names += [f"roof_bag_{i}" for i in range(1, 6)]
    names += [f"station_plate_{s['id']}" for s in D["stations"]]
    if LIFT:
        names.append("body_skirt")
    return names + list(model_damage.NAMES)


def origins():
    out = dict(model_stations.pivots())
    x, top = HALF_W - 0.040, FLOOR + D["doorHeight"]
    for door in D["doors"]:
        half = door["width"] / 2
        for leaf, direction in (("a", 1), ("b", -1)):
            out[f"door_{door['id']}_leaf_{leaf}"] = (x, FLOOR, door["z"] + direction * half)
    del top
    out["ramp_middle"] = (D["halfWidth"] - 0.01 if not FINISH else 1.17, FLOOR, D["doors"][1]["z"])
    for axle, z in AXLES.items():
        for side, sx in (("l", -1), ("r", 1)):
            for p in ("tyre", "rim"):
                out[f"wheel_{axle}{side}_{p}"] = (sx * V["wheel_x"], WHEEL_R, z)
    rack = next(s for s in D["roofSolids"] if s["kind"] == "rack")
    base = rack["y"] - rack["h"] / 2 + 0.05
    for i in range(5):
        out[f"roof_bag_{i + 1}"] = (rack["x"], base, rack["z"] - rack["l"] / 2 + 0.34 + i * V["bag_step"])
    h = D["hatch"]
    out["roof_hatch_lid"] = (h["x"], D["roofY"] + 0.05, h["z"] - h["size"] / 2 - 0.03)
    return out


def model(level):
    kit.State.lod = level
    at = origins()
    parts = {n: kit.Part(n, at.get(n, (0, 0, 0))) for n in part_names()}
    seat = kit.Part("passenger_seat")
    model_shell.shell(parts)
    model_shell.glazing(parts)
    model_shell.window_frames(parts)
    model_shell.lining(parts)
    model_shell.doors(parts)
    model_outside.build(parts)
    model_cabin.build(parts, seat)
    model_stations.build(parts)
    if V.get("party"):
        model_party.build(parts)
    model_damage.build(parts)
    if V.get("paint"):
        dress(parts, seat)
    if LIFT:
        raise_body(parts)
    return parts, seat


def dress(parts, seat):
    """A bus with its own colours: livery, paint outside (and inside, if it says so) and its seats."""
    if V.get("stripes"):
        model_outside.livery(parts)
    extra = V["seat_back"]                                   # a high-backed seat: everything above the shoulders is drawn out
    for v in seat.verts:
        if v.y > 0.80:
            v.y += extra * min(1.0, (v.y - 0.80) / 0.20)
    seat.colour = [V["seats"].get(c, c) for c in seat.colour]
    for name, part in parts.items():
        outer = name.startswith(("body_", "door_", "mirror_", "roof_hatch", "bumper_", "destination_", "route_") + V.get("paint_also", ()))
        paint = V["paint"] if outer and name != "door_pedestal" else V.get("inside", {}) if name in INSIDE_PAINTED else {}
        part.colour = [paint.get(c, c) if k == "toy" else c for c, k in zip(part.colour, part.kind)]


def raise_body(parts):
    """A coach: lift everything above the road gear by LIFT, then add the skirt under it."""
    for name, part in parts.items():
        if not name.startswith(ON_THE_ROAD):
            for v in part.verts:
                v.y += LIFT
            part.origin.y += LIFT
    model_outside.coach(parts)


# ------------------------------------------------------------------ shading
def face_normal(part, face):
    n = Vector()
    for i in range(len(face)):
        a, b = part.verts[face[i]], part.verts[face[(i + 1) % len(face)]]
        n += a.cross(b)
    area = n.length / 2
    return (n.normalized() if n.length > 1e-12 else Vector((0, 1, 0))), area


def soft_normals(part, angle=50.0):
    """Area weighted normals: big faces stay flat, the chamfers between them blend, so edges read as rounded."""
    limit = math.cos(math.radians(angle))
    data = [face_normal(part, f) for f in part.faces]
    around = {}
    keys = [tuple(round(c, 4) for c in v) for v in part.verts]
    for fi, f in enumerate(part.faces):
        for i in f:
            around.setdefault(keys[i], []).append(fi)
    out = []
    for fi, f in enumerate(part.faces):
        mine = data[fi][0]
        loops = []
        for i in f:
            total = Vector()
            for other in around[keys[i]]:
                n, area = data[other]
                if n.dot(mine) >= limit:
                    total += n * area
            loops.append(total.normalized() if total.length > 1e-12 else mine)
        out.append(loops)
    return out


def hemisphere(count=20, seed=7):
    rng = random.Random(seed)
    out = []
    for i in range(count):
        u, v = (i + rng.random()) / count, (i * 0.618034) % 1.0
        r, phi = math.sqrt(u), 2 * math.pi * v
        out.append(Vector((r * math.cos(phi), math.sqrt(max(0.0, 1 - u)), r * math.sin(phi))))
    return out


RAYS = hemisphere()


def tree_of(parts, extra=()):
    verts, faces = [], []
    for part in parts:
        if part.name.startswith("glass_"):
            continue
        base = len(verts)
        verts += part.verts
        faces += [[base + i for i in f] for f, kind in zip(part.faces, part.kind) if kind != "glass"]
    for quad in extra:
        base = len(verts)
        verts += [Vector(v) for v in quad]
        faces.append([base + i for i in range(len(quad))])
    return BVHTree.FromPolygons(verts, faces)


def occlusion(part, normals, tree):
    cache, out = {}, []
    for fi, f in enumerate(part.faces):
        if part.ao[fi] is not None:
            out.append(part.ao[fi])
            continue
        if tree is None or part.kind[fi] != "toy":
            out.append([1.0] * len(f))
            continue
        centre = sum((part.verts[i] for i in f), Vector()) / len(f)
        values = []
        for k, i in enumerate(f):
            p, n = part.verts[i], normals[fi][k]
            to = centre - p
            if to.length > 1e-6:
                p = p + to * min(0.4, 0.022 / to.length)
            key = (tuple(round(c, 3) for c in p), tuple(round(c, 2) for c in n))
            if key not in cache:
                ref = Vector((0, 1, 0)) if abs(n.y) < 0.9 else Vector((1, 0, 0))
                tx = ref.cross(n).normalized()
                tz = n.cross(tx)
                origin = p + n * 0.004
                total = 0.0
                for ray in RAYS:
                    direction = tx * ray.x + n * ray.y + tz * ray.z
                    hit, hit_n, _, dist = tree.ray_cast(origin, direction, AO_REACH)
                    if hit is not None:
                        total += (1.0 - dist / AO_REACH) * (0.5 if hit_n.dot(direction) > 0 else 1.0)
                cache[key] = max(0.64, 1.0 - AO_STRENGTH * 1.6 * total / len(RAYS))
            values.append(cache[key])
        out.append(values)
    return out


# ------------------------------------------------------------------ Blender objects
def materials(atlas):
    made = {}
    for name in ("tt_palette", "tt_palette_glow", "tt_glass"):
        mat = bpy.data.materials.new(name)
        mat.use_nodes = True
        nodes = mat.node_tree.nodes
        bsdf = next(n for n in nodes if n.type == "BSDF_PRINCIPLED")
        bsdf.inputs["Metallic"].default_value = 0.0
        if name == "tt_glass":
            bsdf.inputs["Base Color"].default_value = (0.26, 0.45, 0.55, 1.0)
            bsdf.inputs["Alpha"].default_value = 0.28
            bsdf.inputs["Roughness"].default_value = 0.1
            if hasattr(mat, "blend_method"):
                mat.blend_method = "BLEND"
        else:
            tex = nodes.new("ShaderNodeTexImage")
            tex.image, tex.interpolation = atlas, "Closest"
            mat.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
            bsdf.inputs["Roughness"].default_value = 0.65
            if name == "tt_palette_glow":
                mat.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Emission Color"])
                bsdf.inputs["Emission Strength"].default_value = 0.8
        made[name] = mat
    return made


MATERIAL_OF = {"toy": "tt_palette", "glow": "tt_palette_glow", "glass": "tt_glass"}


def mesh_of(name, part, normals, shade, mats):
    origin = Vector(kit.to_blender(part.origin))
    verts = [Vector(kit.to_blender(v)) - origin for v in part.verts]
    faces = [f[::-1] for f in part.faces]                 # the change of frame mirrors the winding
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, [], faces)
    used = [k for k in ("toy", "glow", "glass") if k in part.kind]
    for kind in used:
        mesh.materials.append(mats[MATERIAL_OF[kind]])
    uv = mesh.uv_layers.new(name="UVMap").data
    loop_normals = []
    assert len(mesh.polygons) == len(faces), name
    for pi, polygon in enumerate(mesh.polygons):
        polygon.material_index = used.index(part.kind[pi])
        polygon.use_smooth = True
        count = len(faces[pi])
        ns, ao = normals[pi][::-1], shade[pi][::-1]
        for k, loop in enumerate(polygon.loop_indices):
            uv[loop].uv = kit.uv_of(part.colour[pi], ao[k], k, count)
            loop_normals.append(Vector(kit.to_blender(ns[k])))
    surfaces.set_family(mesh, [optimise.family_of(name, part.colour[i], part.kind[i]) for i in range(len(faces))])
    mesh.normals_split_custom_set(loop_normals)
    mesh.update()
    return mesh


def link(name, mesh, location):
    obj = bpy.data.objects.new(name, mesh)
    obj.location = location
    bpy.context.scene.collection.objects.link(obj)
    return obj


def undamaged(parts):
    """The parts that are on screen all the time: the hidden damage parts neither shade nor hide the others."""
    return {n: p for n, p in parts.items() if not n.startswith("damage_")}


def build_level(level, mats):
    """{part name: (mesh, location)} for one level of detail; seats share one mesh."""
    parts, seat = model(level)
    if level < 2:
        merged = sum(p.triangles() for p in parts.values())
        for part in parts.values():
            optimise.merge_flat(part)
        merged -= sum(p.triangles() for p in parts.values())
        culled = optimise.cull_hidden(undamaged(parts))
        optimise.merge_flat(seat)
        optimise.cull_alone(seat)
        print(f"TT_OPT LOD{level}: merged away {merged}, culled {culled}, seat {seat.triangles()}")
    seat_floor = [[(-1, 0, -1), (1, 0, -1), (1, 0, 1), (-1, 0, 1)]]
    seat_normals = soft_normals(seat)
    seat_shade = occlusion(seat, seat_normals, tree_of([seat], seat_floor))
    seat_mesh = mesh_of("passenger_seat" if level == 0 else f"passenger_seat_LOD{level}", seat, seat_normals, seat_shade, mats)

    placed = []
    for i, p in enumerate(D["seats"]):                      # seats occlude the floor, walls and housings around them
        twin = kit.Part("seat_copy")
        twin.verts = [v + Vector((p["x"], FLOOR + LIFT, p["z"])) for v in seat.verts]
        twin.faces, twin.kind = seat.faces, seat.kind
        placed.append(twin)
    tree = tree_of(list(undamaged(parts).values()) + placed) if level == 0 else None

    out = {}
    for name, part in parts.items():
        if not part.faces:
            continue
        normals = soft_normals(part)
        shade = occlusion(part, normals, None if name in PAINTED else tree)
        suffix = "" if level == 0 else f"_LOD{level}"
        out[name] = (mesh_of(name + suffix, part, normals, shade, mats), Vector(kit.to_blender(part.origin)))
    for i, p in enumerate(D["seats"]):
        out[f"seat_p_{i}"] = (seat_mesh, Vector(kit.to_blender((p["x"], FLOOR + LIFT, p["z"]))))
    return out


def localise(obj, origin):
    obj.data.transform(origin.matrix_world.inverted() @ obj.matrix_world)
    obj.matrix_world = origin.matrix_world.copy()


def colliders(path, objects):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=str(Path(path).resolve()))
    new = [o for o in bpy.data.objects if o not in before]
    keep = [o for o in new if o.name.startswith("UCX_")]
    for o in new:
        if o not in keep:
            bpy.data.objects.remove(o, do_unlink=True)
    bpy.context.view_layer.update()
    for obj in keep:
        obj.name = obj.name.replace("UCX_col_", "UCX_")
        obj.data.materials.clear()
        owner = re.match(r"UCX_(door_\w+_leaf_[ab]|wheel_\w\w_tyre)_\d+$", obj.name)
        if owner:                                           # colliders of moving parts follow them
            parent = objects[owner.group(1)]
            localise(obj, parent)
            obj.parent = parent
            obj.matrix_parent_inverse = Matrix()
            obj.matrix_basis = Matrix()
    return keep


def triangles(mesh):
    return sum(len(p.vertices) - 2 for p in mesh.polygons)


def select(objects):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objects:
        o.select_set(True)


def save_source(asset, atlas):
    """The editable .blend beside the recipe, with the palette packed into it and no path of this machine."""
    source = Path(__file__).resolve().parent / "source"
    source.mkdir(exist_ok=True)
    atlas.pack()
    atlas.filepath_raw = f"//{asset}_tt_palette.png"
    for packed in atlas.packed_files:
        packed.filepath = atlas.filepath_raw      # the packed copy keeps a path of its own
    # the scene alone: a full save also stores this machine's folders (file browser, last export)
    bpy.data.libraries.write(str(source / f"{asset}.blend"), {bpy.context.scene}, path_remap="NONE", compress=False)


def main(ucx_path, out_dir, report_dir):
    out_dir, report_dir = Path(out_dir).resolve(), Path(report_dir).resolve()
    bpy.ops.wm.read_factory_settings(use_empty=True)
    asset = V["asset"]
    textures = out_dir / f"{asset}_textures"
    textures.mkdir(parents=True, exist_ok=True)
    size = kit.GRID * kit.CELL
    atlas = bpy.data.images.new("tt_palette", size, size, alpha=False)
    atlas.pixels = kit.atlas_pixels()
    atlas.filepath_raw = str(textures / f"{asset}_tt_palette.png")
    atlas.file_format = "PNG"
    atlas.save()
    mats = materials(atlas)

    levels = [build_level(i, mats) for i in range(3)]
    objects, visible = {}, [[], [], []]
    for name, (mesh, location) in levels[0].items():
        objects[name] = link(name, mesh, location)
        visible[0].append(objects[name])
    for level in (1, 2):
        for name in levels[0]:
            if level == 2 and name.startswith(verify.INTERIOR):
                continue
            mesh, location = levels[level].get(name, levels[level - 1].get(name, levels[0][name]))
            if name not in levels[level]:
                levels[level][name] = (mesh, location)
            if triangles(mesh) > triangles(levels[level - 1][name][0]):
                mesh = levels[level - 1][name][0]
                levels[level][name] = (mesh, location)
            visible[level].append(link(f"{name}_LOD{level}", mesh, location))
    bpy.context.view_layer.update()
    hulls = colliders(ucx_path, objects)

    if V.get("r2"):
        save_source(asset, atlas)      # before the exports: they leave their output path in the scene
        atlas.filepath_raw = str(textures / f"{asset}_tt_palette.png")

    everything = [o for group in visible for o in group] + hulls
    select(everything)
    bpy.ops.export_scene.fbx(filepath=str(out_dir / f"{asset}.fbx"), use_selection=True, object_types={"ARMATURE", "MESH", "EMPTY"},
                             apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", bake_space_transform=False,
                             add_leaf_bones=False, bake_anim=False, mesh_smooth_type="FACE", path_mode="STRIP")
    for level in range(3):
        select(visible[level])
        bpy.ops.export_scene.gltf(filepath=str(report_dir / f"{asset}_LOD{level}.glb"), export_format="GLB", use_selection=True)

    per_part = {o.name: triangles(o.data) for o in visible[0]}
    report = {"triangles": {f"LOD{i}": sum(triangles(o.data) for o in visible[i]) for i in range(3)},
              "colliders": len(hulls), "parts": len(visible[0]), "colours": len(kit.COLOURS),
              "largest_parts_LOD0": dict(sorted(per_part.items(), key=lambda kv: -kv[1])[:25]),
              "seat_triangles": [triangles(levels[i]["seat_p_0"][0]) for i in range(3)]}
    (report_dir / "make_report.json").write_text(json.dumps(report, indent=1) + "\n", encoding="utf-8")
    print("TT_REPORT " + json.dumps(report))


if __name__ == "__main__":
    main(*sys.argv[sys.argv.index("--") + 1:])
