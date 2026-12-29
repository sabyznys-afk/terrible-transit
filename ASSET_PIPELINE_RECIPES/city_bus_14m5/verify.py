"""Checks the exported FBX against the baseline model and the layout, mirroring the Unity tests where Blender can.

python ASSET_PIPELINE_RECIPES/city_bus_14m5/verify.py            (run by build.py)
Writes Reports/asset_pipeline/city_bus_14m5/verify.json; exit code 2 when a must-not-break check fails.
"""
import json
import subprocess
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
REPO = HERE.parents[1]
sys.path.insert(0, str(HERE))
sys.dont_write_bytecode = True
from layout import LAYOUT_FILE, LIFT, R2, V  # noqa: E402

REPORTS = REPO / "Reports/asset_pipeline" / V["reports"]
FBX = REPO / "Game/Assets/Art/WN" / V["folder"] / (V["asset"] + ".fbx")

# the parts CityBus14Builder.cs drops at the farthest level
INTERIOR = ("seat_", "grab_", "control_", "station_plate_", "interior_lining", "dashboard", "driver_", "steering_column",
            "navigator_desk", "fare_box", "entertainer_", "door_pedestal", "door_sill_marks", "roof_access_ladder", "supervisor_desk",
            "mechanic_panel", "ceiling_lights", "floor", "wheel_housings")


def outside():
    sys.path.insert(0, str(REPO / "Tools" / "AssetPipeline"))
    sys.dont_write_bytecode = True
    import wn_env
    done = subprocess.run([wn_env.blender(), "--background", "--factory-startup", "--python-exit-code", "1", "--python", str(HERE / "verify.py"), "--"],
                          capture_output=True, text=True, encoding="utf-8", errors="replace")
    lines = [l for l in done.stdout.splitlines() if l.startswith("TT_VERIFY")]
    print("\n".join(lines) if lines else done.stdout[-3000:] + done.stderr[-3000:])
    raise SystemExit(done.returncode)


def inside():
    import bpy
    from mathutils import Vector
    from mathutils.bvhtree import BVHTree
    sys.path.insert(0, str(HERE))
    sys.dont_write_bytecode = True
    import model_stations

    layout = json.loads(LAYOUT_FILE.read_text(encoding="utf-8"))
    new = {n["name"]: n for n in json.loads((REPORTS / "fbx_verify.json").read_text(encoding="utf-8"))["nodes"]}
    # a bus without an earlier model of its own is compared with itself: only the absolute checks mean anything there
    baseline = REPORTS / "baseline/fbx_verify.json"
    old = {n["name"]: n for n in json.loads(baseline.read_text(encoding="utf-8"))["nodes"]} if baseline.exists() else dict(new)
    lod = lambda n: 1 if n.endswith("_LOD1") else 2 if n.endswith("_LOD2") else 0
    base = lambda n: n.rsplit("_LOD", 1)[0]
    visible = lambda nodes, level: [n for k, n in nodes.items() if not k.startswith("UCX_") and lod(k) == level]
    failures, out = [], {}

    # interior parts have no LOD2 node: CityBus14Builder never shows them at that distance
    dropped = {n for n in old if n.endswith("_LOD2") and n.startswith(INTERIOR)}
    out["missing_nodes"] = sorted(set(old) - set(new) - dropped)
    if R2 and (not baseline.exists() or set(new) - set(old)):      # the variant only adds geometry to the city bus's nodes
        failures.append("no city bus export to compare with, or nodes the city bus does not have")
    stray = sorted(n for n in new if n.endswith("_LOD2") and n.startswith(INTERIOR))
    if stray:
        failures.append("interior LOD2 meshes exported: " + ", ".join(stray[:4]))
    out["added_nodes"] = sorted(n for n in set(new) - set(old) if lod(n) == 0)
    if out["missing_nodes"]:
        failures.append("nodes missing")

    moved, parents = [], []
    for name in sorted(set(old) & set(new)):
        if max(abs(a - b) for a, b in zip(old[name]["origin"], new[name]["origin"])) > 0.001:
            moved.append([name, old[name]["origin"], new[name]["origin"]])
        if old[name]["parent"] != new[name]["parent"]:
            parents.append(name)
    out["moved_pivots"], out["changed_parents"] = moved, parents
    if moved or parents:
        failures.append("pivots or parents changed")

    colliders = [n for n in old if n.startswith("UCX_")]
    out["collider_count"] = [len(colliders), len([n for n in new if n.startswith("UCX_")])]
    changed = [n for n in colliders if n in new and max(abs(a - b) for k in ("min", "max") for a, b in zip(old[n][k], new[n][k])) > 0.001]
    out["changed_colliders"] = changed
    if changed or out["collider_count"][0] != out["collider_count"][1]:
        failures.append("collider set changed")

    def bounds(nodes):
        parts = visible(nodes, 0)
        return [min(p["min"][i] for p in parts) for i in range(3)], [max(p["max"][i] for p in parts) for i in range(3)]

    (l0, h0), (l1, h1) = bounds(old), bounds(new)
    out["bounds_baseline"], out["bounds_new"] = [l0, h0], [l1, h1]
    out["bounds_delta_m"] = round(max(abs(a - b) for a, b in zip(l0 + h0, l1 + h1)), 4)
    if out["bounds_delta_m"] > 0.01:
        failures.append("outer dimensions changed by more than 1 cm")
    deltas = {}
    for name in sorted(set(old) & set(new)):
        if lod(name) or name.startswith("UCX_"):
            continue
        d = max(abs(a - b) for k in ("min", "max") for a, b in zip(old[name][k], new[name][k]))
        if d > 0.02:
            deltas[name] = round(d, 3)
    out["node_bounds_changed_over_2cm"] = dict(sorted(deltas.items(), key=lambda kv: -kv[1]))

    # ---- the FBX itself
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(FBX))
    bpy.context.view_layer.update()
    trees, boxes = {}, {}
    for obj in bpy.context.scene.objects:
        if obj.type != "MESH" or obj.name.startswith(("UCX_", "damage_")) or lod(obj.name):      # damage parts are hidden until the bus is hurt
            continue
        verts = [obj.matrix_world @ v.co for v in obj.data.vertices]
        trees[obj.name] = BVHTree.FromPolygons(verts, [list(p.vertices) for p in obj.data.polygons])
        boxes[obj.name] = (Vector([min(v[i] for v in verts) for i in range(3)]), Vector([max(v[i] for v in verts) for i in range(3)]))
    to_blender = lambda x, y, z: Vector((-x, -z, y))

    def near(point, radius, names):
        hits = []
        for name in names:
            low, high = boxes[name]
            if any(point[i] < low[i] - radius or point[i] > high[i] + radius for i in range(3)):
                continue
            if trees[name].find_nearest(point, radius)[0] is not None:
                hits.append(name)
        return hits

    # Nothing_Visible_Pokes_Into_A_Standing_Crew_Member
    radius = layout["crewRadius"] - 0.025
    pokes = []
    for s in layout["stations"]:
        allowed = {"control_" + s["id"]} | ({"driver_seat", "control_Driver", "steering_column"} if s["id"] == "Driver" else set())
        bottom, top = s["y"] + radius + 0.012, s["y"] + s["height"] - radius
        found = set()
        steps = int((top - bottom) / 0.02) + 1
        for i in range(steps + 1):
            y = bottom + (top - bottom) * i / steps
            found.update(near(to_blender(s["x"], y, s["z"]), radius, [n for n in trees if n not in allowed]))
        pokes += [f"{s['id']}: {n}" for n in sorted(found)]
    out["crew_capsule_intrusions"] = pokes
    if pokes:
        failures.append("visible geometry inside a crew capsule")

    # station cameras: nothing visible within 10 cm of the eye; the control in sight
    eyes, hidden = [], []
    for s in layout["stations"]:
        eye = to_blender(s["x"], s["y"] + s["eye"], s["z"])
        eyes += [f"{s['id']}: {n}" for n in near(eye, 0.10, list(trees))]
        target = to_blender(s["cx"], s["cy"], s["cz"])
        ray = target - eye
        for name, tree in trees.items():
            if name == "control_" + s["id"] or name.startswith("glass_"):
                continue
            if tree.ray_cast(eye, ray.normalized(), ray.length - 0.12)[0] is not None:
                hidden.append(f"{s['id']}: {name}")
    out["geometry_at_station_eyes"], out["controls_occluded"] = eyes, hidden
    road = to_blender(0.0, 0.0, layout["halfLength"] + 15.0)
    blocked = []
    for s in layout["stations"]:
        if s["id"] not in ("Driver", "Navigator"):
            continue
        eye = to_blender(s["x"], s["y"] + s["eye"], s["z"])
        ray = road - eye
        blocked += [f"{s['id']}: {n}" for n, t in trees.items() if not n.startswith("glass_") and t.ray_cast(eye, ray.normalized(), ray.length)[0] is not None]
    out["road_view_blocked_by_visible_geometry"] = blocked

    # station plates: one height, and the whole face in sight from the station's own eye
    heights, hidden_plates = {}, []
    for s in layout["stations"]:
        name = "station_plate_" + s["id"]
        eye = to_blender(s["x"], s["y"] + s["eye"], s["z"])
        centre, normal = model_stations.plate_pose(s["id"])
        centre = centre + Vector((0, LIFT, 0))
        low, high = boxes[name]
        heights[s["id"]] = round(centre.y, 3)
        if not low.z - 0.001 <= centre.y <= high.z + 0.001:
            failures.append(name + " is not at its pose")
        right = Vector((0, 1, 0)).cross(-normal).normalized()
        clear, total = 0, 0
        for u in (-0.16, -0.08, 0.0, 0.08, 0.16):
            for v in (-0.09, 0.0, 0.09):
                p = centre + right * u + Vector((0, 1, 0)) * v + normal * 0.022
                target = to_blender(*p)
                ray = target - eye
                total += 1
                blockers = [n for n, t in trees.items() if n != name and not n.startswith("glass_")
                            and t.ray_cast(eye, ray.normalized(), ray.length - 0.004)[0] is not None]
                own = trees[name].ray_cast(eye, ray.normalized(), ray.length - 0.02)[0]
                if blockers or own is not None:
                    hidden_plates.append(f"{s['id']}: ({u}, {v}) behind {blockers or [name]}")
    out["plate_centre_heights"], out["plate_points_hidden_from_station_eye"] = heights, hidden_plates
    if hidden_plates or len(set(heights.values())) != 1:
        failures.append("a station plate is hidden or at another height")

    # hinges and axles
    hinges = {}
    for d in layout["doors"]:
        for leaf in "ab":
            name = f"door_{d['id']}_leaf_{leaf}"
            low, high = boxes[name]
            pivot = Vector(new[name]["origin"])
            offset = abs((low.y + high.y) / 2 - pivot.y)
            hinges[name] = round(offset, 3)
            if abs(offset - d["width"] / 4) > 0.08 or -pivot.x <= layout["halfWidth"] - 0.08:
                failures.append(name + " hinge")
    axles = {}
    for axle in V["axles"]:
        for side in "lr":
            name = f"wheel_{axle}{side}_tyre"
            low, high = boxes[name]
            off = ((low + high) / 2 - Vector(new[name]["origin"])).length
            axles[name] = round(off, 4)
            if off > 0.02:
                failures.append(name + " axle")
    out["door_hinge_offsets"], out["tyre_centre_offsets"] = hinges, axles

    # budgets as Unity counts them
    totals = [sum(n["tris"] for n in visible(new, i)) for i in range(3)]
    far = [n for n in visible(new, 2) if not base(n["name"]).startswith(INTERIOR)]
    out["triangles"] = {"LOD0": totals[0], "LOD1": totals[1], "LOD2_all_nodes": totals[2], "LOD2_as_unity_shows_it": sum(n["tris"] for n in far)}
    out["lod_names"] = {"LOD1": sorted(n["name"] for n in visible(new, 1)), "LOD2": sorted(n["name"] for n in far)}
    materials = sorted({m for k, n in new.items() if not k.startswith("UCX_") for m in n["materials"]})
    out["materials"] = materials
    if totals[0] > 60000 or totals[1] > 30000 or out["triangles"]["LOD2_as_unity_shows_it"] > 12000 or len(materials) > 12:
        failures.append("budget")

    out["failures"] = failures
    (REPORTS / "verify.json").write_text(json.dumps(out, indent=1) + "\n", encoding="utf-8")
    for key in ("missing_nodes", "added_nodes", "moved_pivots", "changed_parents", "collider_count", "changed_colliders", "bounds_delta_m",
                "bounds_baseline", "bounds_new", "node_bounds_changed_over_2cm", "crew_capsule_intrusions", "geometry_at_station_eyes",
                "controls_occluded", "road_view_blocked_by_visible_geometry", "plate_centre_heights", "plate_points_hidden_from_station_eye", "triangles",
                "materials", "failures"):
        print("TT_VERIFY", key, json.dumps(out[key]))
    sys.exit(2 if failures else 0)


if __name__ == "__main__":
    try:
        import bpy  # noqa: F401
    except ImportError:
        outside()
    else:
        inside()
