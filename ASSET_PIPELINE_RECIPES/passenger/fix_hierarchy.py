"""Rewrite a BoneDry skinned GLB into a hierarchical, single-mesh, -Y facing GLB (stdlib only).

python fix_hierarchy.py IN.unity.glb OUT.glb REPORT.json

BoneDry 0.2.0 exports every bone as a sibling under the root with world-space keys (the tree is only
recorded in node.extras.bonedry_parent), which gives Unity no skeleton hierarchy. Its .unity.glb also
adds twist bones but bakes their tracks into the first packed clip only. This script:
  1. parents the bones as bonedry_parent says and converts rest pose and keys to parent-local,
  2. gives a bone without a track in a clip its rest offset from its parent (follows the limb),
  3. turns the character from BoneDry's +X walk direction to face -Y (Z-up), i.e. +Z in glTF,
  4. merges the per-part skinned meshes into one mesh with one material slot per part,
  5. adds hard edges (40 deg) by splitting vertices after skinning, so split copies share weights.
"""
import json
import math
import struct
import sys

S = math.sqrt(0.5)
TURN = (0.0, -S, 0.0, S)  # -90 deg about glTF +Y (up): +X -> +Z


def qmul(a, b):
    ax, ay, az, aw = a
    bx, by, bz, bw = b
    return (aw * bx + ax * bw + ay * bz - az * by, aw * by - ax * bz + ay * bw + az * bx,
            aw * bz + ax * by - ay * bx + az * bw, aw * bw - ax * bx - ay * by - az * bz)


def qinv(q):
    return (-q[0], -q[1], -q[2], q[3])


def qnorm(q):
    n = math.sqrt(sum(c * c for c in q))
    return tuple(c / n for c in q)


def qrot(q, v):
    return qmul(qmul(q, (v[0], v[1], v[2], 0.0)), qinv(q))[:3]


def hard_edges(positions, triangles, crease_deg=40.0):
    """Split vertices where faces meet at more than crease_deg; returns (source index, normal, triangles)."""
    faces = []
    for a, b, c in triangles:
        u = [positions[b][k] - positions[a][k] for k in range(3)]
        v = [positions[c][k] - positions[a][k] for k in range(3)]
        n = (u[1] * v[2] - u[2] * v[1], u[2] * v[0] - u[0] * v[2], u[0] * v[1] - u[1] * v[0])
        length = math.sqrt(sum(x * x for x in n)) or 1.0
        faces.append((n, tuple(x / length for x in n)))
    limit = math.cos(math.radians(crease_deg))
    groups, corners = {}, []  # vertex -> [[seed unit normal, area-weighted sum, new index]]
    source, sums = [], []
    for (n, unit), triangle in zip(faces, triangles):
        corner = []
        for vertex in triangle:
            found = next((g for g in groups.setdefault(vertex, []) if sum(x * y for x, y in zip(g[0], unit)) >= limit), None)
            if found is None:
                found = [unit, len(source)]
                groups[vertex].append(found)
                source.append(vertex)
                sums.append([0.0, 0.0, 0.0])
            for k in range(3):
                sums[found[1]][k] += n[k]
            corner.append(found[1])
        corners.append(corner)
    normals = []
    for n in sums:
        length = math.sqrt(sum(x * x for x in n)) or 1.0
        normals.append(tuple(x / length for x in n))
    return source, normals, corners


def compose(a, b):
    """(pos, quat) of b expressed in a's parent space."""
    return (tuple(x + y for x, y in zip(a[0], qrot(a[1], b[0]))), qnorm(qmul(a[1], b[1])))


def inverse(t):
    qi = qinv(t[1])
    return (tuple(-c for c in qrot(qi, t[0])), qi)


COUNT = {"SCALAR": 1, "VEC3": 3, "VEC4": 4, "MAT4": 16}
FMT = {5126: "f", 5123: "H", 5125: "I"}


def main(source, target, report):
    data = open(source, "rb").read()
    size = struct.unpack_from("<I", data, 12)[0]
    gltf = json.loads(data[20:20 + size])
    blob = data[28 + size:]
    nodes = gltf["nodes"]

    def read(index):
        acc = gltf["accessors"][index]
        view = gltf["bufferViews"][acc["bufferView"]]
        n = COUNT[acc["type"]]
        flat = struct.unpack_from("<%d%s" % (acc["count"] * n, FMT[acc["componentType"]]),
                                  blob, view.get("byteOffset", 0) + acc.get("byteOffset", 0))
        return [flat[i:i + n] for i in range(0, len(flat), n)]

    out, views, accessors = bytearray(), [], []

    def write(rows, ctype, kind, bounds=False, array_target=None):
        while len(out) % 4:
            out.append(0)
        flat = [c for row in rows for c in row]
        view = {"buffer": 0, "byteOffset": len(out), "byteLength": len(flat) * struct.calcsize(FMT[ctype])}
        if array_target:
            view["target"] = array_target
        out.extend(struct.pack("<%d%s" % (len(flat), FMT[ctype]), *flat))
        views.append(view)
        acc = {"bufferView": len(views) - 1, "componentType": ctype, "count": len(rows), "type": kind}
        if bounds:
            acc["min"] = [min(r[i] for r in rows) for i in range(len(rows[0]))]
            acc["max"] = [max(r[i] for r in rows) for i in range(len(rows[0]))]
        accessors.append(acc)
        return len(accessors) - 1

    skinned = [n for n in nodes if "skin" in n]
    joints = sorted({j for n in skinned for j in gltf["skins"][n["skin"]]["joints"]})  # parts bind to bone subsets
    names = [nodes[j]["name"] for j in joints]
    parents = [nodes[j].get("extras", {}).get("bonedry_parent") for j in joints]
    parents = [names.index(p) if p else None for p in parents]
    order, seen = [], set()
    while len(order) < len(names):
        for i, p in enumerate(parents):
            if i not in seen and (p is None or p in seen):
                order.append(i)
                seen.add(i)

    turn = ((0.0, 0.0, 0.0), TURN)
    rest = [compose(turn, (tuple(nodes[j]["translation"]), tuple(nodes[j]["rotation"]))) for j in joints]
    local = [rest[i] if p is None else compose(inverse(rest[p]), rest[i]) for i, p in enumerate(parents)]

    animations, clips = [], []
    for anim in gltf["animations"]:
        tracks, times = {}, None
        for channel in anim["channels"]:
            sampler = anim["samplers"][channel["sampler"]]
            path = channel["target"]["path"]
            assert path in ("translation", "rotation"), "unexpected channel " + path
            times = read(sampler["input"])
            tracks.setdefault(channel["target"]["node"], {})[path] = read(sampler["output"])
        frames = len(times)
        world = [None] * len(joints)
        keys = [None] * len(joints)
        for i in order:
            p, track = parents[i], tracks.get(joints[i])
            if track:
                world[i] = [compose(turn, (track["translation"][f], track["rotation"][f])) for f in range(frames)]
            else:
                world[i] = [local[i] if p is None else compose(world[p][f], local[i]) for f in range(frames)]
            keys[i] = [world[i][f] if p is None else compose(inverse(world[p][f]), world[i][f]) for f in range(frames)]
        time_acc = write(times, 5126, "SCALAR", bounds=True)
        samplers, channels = [], []
        for i in range(len(joints)):
            quats, previous = [], None
            for _, q in keys[i]:
                if previous and sum(a * b for a, b in zip(q, previous)) < 0:
                    q = tuple(-c for c in q)
                quats.append(q)
                previous = q
            for path, kind, rows in (("translation", "VEC3", [k[0] for k in keys[i]]), ("rotation", "VEC4", quats)):
                samplers.append({"input": time_acc, "interpolation": "LINEAR", "output": write(rows, 5126, kind)})
                channels.append({"sampler": len(samplers) - 1, "target": {"node": i + 1, "path": path}})
        animations.append({"name": anim["name"], "samplers": samplers, "channels": channels})
        clips.append({"name": anim["name"], "frames": frames, "length_s": round(times[-1][0], 6),
                      "bones_without_source_track": [names[i] for i in range(len(joints)) if joints[i] not in tracks]})

    primitives, materials, weight_stats = [], [], []
    for node in skinned:
        prim = gltf["meshes"][node["mesh"]]["primitives"][0]
        attrs = prim["attributes"]
        positions = [qrot(TURN, v) for v in read(attrs["POSITION"])]
        own = gltf["skins"][node["skin"]]["joints"]
        j_rows, w_rows = read(attrs["JOINTS_0"]), read(attrs["WEIGHTS_0"])
        j_rows = [tuple(joints.index(own[j]) for j in row) for row in j_rows]
        share = {}
        for js, ws in zip(j_rows, w_rows):
            for j, w in zip(js, ws):
                share[names[j]] = share.get(names[j], 0.0) + w / len(j_rows)
        weight_stats.append({"part": node["name"], "verts": len(positions),
                             "min_weight_sum": round(min(sum(w) for w in w_rows), 5),
                             "mean_weight_top": {k: round(v, 3) for k, v in sorted(share.items(), key=lambda x: -x[1])[:6]}})
        flat = [row[0] for row in read(prim["indices"])]
        source_index, normals, triangles = hard_edges(positions, [flat[i:i + 3] for i in range(0, len(flat), 3)])
        positions, j_rows, w_rows = ([rows[i] for i in source_index] for rows in (positions, j_rows, w_rows))
        materials.append(gltf["materials"][prim["material"]])
        primitives.append({"material": len(materials) - 1,
                           "indices": write([(i,) for t in triangles for i in t], 5125, "SCALAR", array_target=34963),
                           "attributes": {"POSITION": write(positions, 5126, "VEC3", True, 34962),
                                          "NORMAL": write(normals, 5126, "VEC3", array_target=34962),
                                          "JOINTS_0": write(j_rows, 5123, "VEC4", array_target=34962),
                                          "WEIGHTS_0": write(w_rows, 5126, "VEC4", array_target=34962)}})

    inverse_binds = []
    for t in rest:
        pos, q = inverse(t)
        cols = [qrot(q, axis) for axis in ((1, 0, 0), (0, 1, 0), (0, 0, 1))]
        inverse_binds.append([*cols[0], 0, *cols[1], 0, *cols[2], 0, *pos, 1])

    # node 0 = character root, 1..n = bones, n+1 = skinned mesh
    new_nodes = [{"name": nodes[0]["name"], "children": [i + 1 for i, p in enumerate(parents) if p is None] + [len(joints) + 1]}]
    for i, name in enumerate(names):
        node = {"name": name, "translation": list(local[i][0]), "rotation": list(local[i][1])}
        children = [c + 1 for c, p in enumerate(parents) if p == i]
        if children:
            node["children"] = children
        new_nodes.append(node)
    new_nodes.append({"name": "passenger_body", "mesh": 0, "skin": 0})

    result = {
        "asset": {"version": "2.0", "generator": "BoneDry 0.2.0 + fix_hierarchy.py"},
        "scene": 0, "scenes": [{"nodes": [0]}], "nodes": new_nodes,
        "meshes": [{"name": "passenger_body", "primitives": primitives}], "materials": materials,
        "skins": [{"joints": list(range(1, len(joints) + 1)),
                   "inverseBindMatrices": write(inverse_binds, 5126, "MAT4")}],
        "animations": animations, "buffers": [{"byteLength": len(out)}],
        "bufferViews": views, "accessors": accessors,
    }
    text = json.dumps(result, separators=(",", ":")).encode()
    text += b" " * (-len(text) % 4)
    out.extend(b"\0" * (-len(out) % 4))
    with open(target, "wb") as handle:
        handle.write(struct.pack("<4sII", b"glTF", 2, 28 + len(text) + len(out)))
        handle.write(struct.pack("<I4s", len(text), b"JSON") + text)
        handle.write(struct.pack("<I4s", len(out), b"BIN\0") + out)
    summary = {"bones": {n: (names[p] if p is not None else None) for n, p in zip(names, parents)},
               "clips": clips, "weights": weight_stats}
    with open(report, "w", encoding="utf-8", newline="\n") as handle:
        json.dump(summary, handle, indent=1)
        handle.write("\n")


if __name__ == "__main__":
    main(*sys.argv[1:4])
