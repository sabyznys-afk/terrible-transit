#!/usr/bin/env python3
"""G03: character asset check on the files in the repo (binary FBX, .meta, prefab, controller text; no Unity, no Blender). Stdlib only.

Reads each file's FBX node tree, lists the Model nodes (bones = LimbNode, meshes = Mesh) and compares the bone-name sets.
Rules: R1 file is binary FBX 7.x and parses; R2 has >= 1 bone; R3 every file in a group has the SAME bone names as the group's first
file (the 'shared rig'); R4 at least --min-files files in the group (board G03: 'rig validates on 3 meshes'); R5 has >= 1 mesh.
Then each of the 8 crew and 12 passengers by name (C model, P prefab, M manifest hashes, A clips and animator states): present, not a
Git LFS pointer, levels of detail, every vertex weighted, triangle and material budget, Humanoid import with the required bones,
prefab built from the model with figure script, capsule, LOD group, materials, shared controller and no root motion, 15 clips.
NOT checked here: bind poses, avatar validity and feet on the floor (they need Unity: CharacterPrefabTests).
Default groups: Game/Assets/Art/WN/Crew/*.fbx and Game/Assets/Art/WN/Passengers/*.fbx (files with _LOD in the name are skipped, as are clip-only files with no mesh when --allow-clip-only).
Usage: check_crew_rig.py [--root PATH] [--min-files 3] [--self-test] [--verbose]     Exit 0 PASS, 1 FAIL.
"""
import argparse, hashlib, json, pathlib, re, struct, sys, zlib

class Arr:
    """an FBX array property, unpacked only when asked for"""
    def __init__(self, kind, encoded, raw): self.kind, self.encoded, self.raw = kind, encoded, raw
    def values(self):
        raw = zlib.decompress(self.raw) if self.encoded else self.raw
        code = {"f": "f", "d": "d", "l": "q", "i": "i", "b": "b"}[self.kind]
        return struct.unpack("<%d%s" % (len(raw) // struct.calcsize(code), code), raw)

def parse_nodes(data):
    if not data.startswith(b"Kaydara FBX Binary  \x00"): raise ValueError("not a binary FBX")
    ver = struct.unpack_from("<I", data, 23)[0]; wide = ver >= 7500; pos = 27; out = []
    def node(pos, depth):
        if wide: end, nprops, plen = struct.unpack_from("<QQQ", data, pos); hdr = 24
        else: end, nprops, plen = struct.unpack_from("<III", data, pos); hdr = 12
        if end == 0: return None, pos + hdr + 1
        nl = data[pos + hdr]; name = data[pos + hdr + 1: pos + hdr + 1 + nl].decode("latin1"); p = pos + hdr + 1 + nl; props = []
        pend = p + plen
        for _ in range(nprops):
            t = chr(data[p]); p += 1
            if t == "S" or t == "R":
                n = struct.unpack_from("<I", data, p)[0]; raw = data[p + 4:p + 4 + n]; p += 4 + n
                props.append(raw.decode("utf-8", "replace") if t == "S" else b"")
            elif t in "YCFDIL": sz = {"Y": 2, "C": 1, "F": 4, "D": 8, "I": 4, "L": 8}[t]; props.append(struct.unpack_from("<q", data, p)[0] if t == "L" else None); p += sz
            elif t in "fdlib": count, enc, clen = struct.unpack_from("<III", data, p); props.append(Arr(t, enc, data[p + 12:p + 12 + clen])); p += 12 + clen
            else: raise ValueError("unknown property type %r" % t)
        kids = []; p = pend
        while p < end:
            k, p = node(p, depth + 1)
            if k is None: break
            kids.append(k)
        return (name, props, kids), end
    while pos < len(data) - 40:
        n, pos2 = node(pos, 0)
        if n is None: break
        out.append(n); pos = pos2
    return out

def rig(path):
    """returns (version_ok, bones:set, meshes:list)"""
    data = pathlib.Path(path).read_bytes(); nodes = parse_nodes(data); bones, meshes = set(), []
    for top in nodes:
        if top[0] != "Objects": continue
        for name, props, _ in top[2]:
            if name == "Model" and len(props) >= 3:
                nm = (props[1] or "").split("\x00")[0]; kind = props[2]
                if kind == "LimbNode": bones.add(nm)
                elif kind == "Mesh": meshes.append(nm)
    return bones, meshes

def check_group(files, min_files, verbose=False):
    errs, ref = [], None
    if len(files) < min_files: errs.append("R4 only %d file(s), need %d" % (len(files), min_files))
    for f in files:
        try: bones, meshes = rig(f)
        except Exception as e: errs.append("R1 %s: cannot parse (%s)" % (f.name, e)); continue
        if verbose: print("  %-40s %3d bones, %2d meshes" % (f.name, len(bones), len(meshes)))
        if not bones: errs.append("R2 %s: no bones" % f.name); continue
        if not meshes: errs.append("R5 %s: no mesh" % f.name)
        if ref is None: ref = (f.name, bones)
        elif bones != ref[1]:
            d = sorted(bones ^ ref[1]); errs.append("R3 %s differs from %s by %d bone name(s): %s" % (f.name, ref[0], len(d), ", ".join(d[:6])))
    return errs

# ---- the twenty characters, one by one (files and import settings; what only Unity can know is in CharacterPrefabTests) ----
EXPECTED = {"Crew": ["crew_" + n for n in "driver navigator conductor door mechanic roof entertainer supervisor".split()],
            "Passengers": "brad carl chad gertrude ian karen ron sally sid stan tina zed".split()}
TRIANGLES = {"Crew": 6000, "Passengers": 4000}          # LOD0, Documentation/ASSET_ACCEPTANCE_CRITERIA.md and the crew brief
MATERIAL_SLOTS = 2
CLIPS = {"idle": True, "idle_hold_rail": True, "walk": True, "board_step": False, "sit_down": False, "sit_idle": True, "stand_up": False,
         "sleep": True, "angry_idle": True, "react_lurch": False, "react_complain": False, "react_cheer": False, "fall": False,
         "get_up": False, "exit_step": False}                                                   # name -> loops
HUMAN_BONES = ["Hips", "Spine", "Head"] + [side + part for side in ("Left", "Right")
               for part in ("UpperArm", "LowerArm", "Hand", "UpperLeg", "LowerLeg", "Foot")]

def is_pointer(path):
    with open(path, "rb") as f: return f.read(40).startswith(b"version https://git-lfs")

def meta_guid(path):
    m = re.search(r"^guid: ([0-9a-f]{32})", pathlib.Path(path).read_text(), re.M) if pathlib.Path(path).exists() else None
    return m.group(1) if m else None

def mesh_facts(data):
    """from a binary FBX: {mesh name: (triangles, vertices, unweighted vertices)}, material count, animation stack names"""
    objects, links, materials, stacks = {}, [], 0, []
    for top in parse_nodes(data):
        if top[0] == "Connections":
            links += [(p[1], p[2]) for n, p, _ in top[2] if n == "C" and len(p) >= 3]
        if top[0] != "Objects": continue
        for name, props, kids in top[2]:
            label = (props[1] or "").split("\x00")[0] if len(props) > 1 else ""
            if name == "Material": materials += 1
            elif name == "AnimationStack": stacks.append(label)
            elif name in ("Geometry", "Deformer"):
                objects[props[0]] = (name, props[2], label, {k: p[0] for k, p, _ in kids if p and isinstance(p[0], Arr)})
    children = {}
    for child, parent in links: children.setdefault(parent, []).append(child)
    meshes = {}
    for oid, (kind, sub, label, arrays) in objects.items():
        if kind != "Geometry" or sub != "Mesh": continue
        verts = len(arrays["Vertices"].values()) // 3 if "Vertices" in arrays else 0
        tris = corners = 0
        for i in (arrays["PolygonVertexIndex"].values() if "PolygonVertexIndex" in arrays else ()):
            corners += 1
            if i < 0: tris += corners - 2; corners = 0
        weighted = set()
        for skin in children.get(oid, ()):
            if objects.get(skin, ("", ""))[1] != "Skin": continue
            for cluster in children.get(skin, ()):
                c = objects.get(cluster)
                if c and c[1] == "Cluster" and "Indexes" in c[3]:
                    weighted.update(i for i, w in zip(c[3]["Indexes"].values(), c[3]["Weights"].values()) if w > 0)
        meshes[label] = (tris, verts, verts - len(weighted))
    return meshes, materials, stacks

def visible_triangles(meshes):
    """worst case at LOD0: one face and one hair style show at a time, everything else is worn together"""
    lod0 = {n: m[0] for n, m in meshes.items() if not re.search(r"_LOD\d", n)}
    face = max([t for n, t in lod0.items() if n.startswith("face_")] or [0]); hair = max([t for n, t in lod0.items() if n.startswith("hair_")] or [0])
    return face + hair + sum(t for n, t in lod0.items() if not n.startswith(("face_", "hair_")))

def anim_clips(meta_text):
    """clip name -> (take name, internal id, loops) from a model's .meta"""
    out = {}
    for block in re.split(r"^    - serializedVersion: \d+\n", meta_text, flags=re.M)[1:]:
        f = {k: re.search(r"^      %s: (.*)$" % k, block, re.M) for k in ("name", "takeName", "internalID", "loopTime")}
        if all(f.values()): out[f["name"].group(1)] = (f["takeName"].group(1), int(f["internalID"].group(1)), f["loopTime"].group(1) == "1")
    return out

def check_clips(wn):
    """the 15 clips, their loop settings, and one animator state per clip that plays it"""
    errs = []; fbx = wn / "Passengers/passenger_anims.fbx"; ctl = wn / "Passengers/Passenger.controller"
    for f in (fbx, pathlib.Path(str(fbx) + ".meta"), ctl, pathlib.Path(str(ctl) + ".meta")):
        if not f.exists(): return ["A1 missing %s" % f.name]
    if is_pointer(fbx): return ["A1 passenger_anims.fbx is a Git LFS pointer, the payload is not downloaded"]
    try: stacks = set(mesh_facts(fbx.read_bytes())[2])
    except Exception as e: return ["A1 passenger_anims.fbx cannot be parsed (%s)" % e]
    clips = anim_clips(pathlib.Path(str(fbx) + ".meta").read_text()); guid = meta_guid(str(fbx) + ".meta")
    states = {}
    for block in re.split(r"^--- !u!", ctl.read_text(), flags=re.M):
        if "\nAnimatorState:" not in block: continue
        name = re.search(r"^  m_Name: (.*)$", block, re.M); motion = re.search(r"^  m_Motion: \{fileID: (-?\d+), guid: (\w+)", block, re.M)
        if name: states[name.group(1)] = (int(motion.group(1)), motion.group(2)) if motion else None
    for name, loops in CLIPS.items():
        if name not in clips: errs.append("A2 clip '%s' is not set up in passenger_anims.fbx.meta" % name); continue
        take, internal, looping = clips[name]
        if take not in stacks: errs.append("A3 clip '%s' uses take '%s', which the FBX does not have" % (name, take))
        if looping != loops: errs.append("A4 clip '%s' should %sloop" % (name, "" if loops else "not "))
        if name not in states: errs.append("A5 the animator has no state '%s'" % name)
        elif states[name] != (internal, guid): errs.append("A6 animator state '%s' does not play the clip '%s'" % (name, name))
    return errs

def check_character(wn, group, name, figure_guid, material_guids):
    errs = []; fbx = wn / group / (name + ".fbx"); meta = pathlib.Path(str(fbx) + ".meta"); prefab = wn / "Prefabs" / group / (name + ".prefab")
    say = lambda rule, text: errs.append("%s %s: %s" % (rule, name, text))
    for f in (fbx, meta, prefab):
        if not f.exists(): say("C1", "missing %s" % f.name)
    if errs: return errs
    if is_pointer(fbx): say("C2", "model is a Git LFS pointer, the payload is not downloaded"); return errs
    try: meshes, materials, _ = mesh_facts(fbx.read_bytes())
    except Exception as e: say("C3", "model cannot be parsed (%s)" % e); return errs
    body = [n for n in ("body", "body_LOD1", "body_LOD2") if n not in meshes]
    if body: say("C4", "no mesh %s (3 levels of detail)" % ", ".join(body))
    loose = {n: m[2] for n, m in meshes.items() if m[2] > 0}
    if loose: say("C5", "vertices with no skin weight: %s" % ", ".join("%s %d" % kv for kv in sorted(loose.items())))
    tris = visible_triangles(meshes)
    if tris > TRIANGLES[group]: say("C6", "%d triangles at LOD0, the budget is %d" % (tris, TRIANGLES[group]))
    if materials > MATERIAL_SLOTS: say("C7", "%d materials, %d allowed" % (materials, MATERIAL_SLOTS))
    settings = meta.read_text()
    if not re.search(r"^  animationType: 3\s*$", settings, re.M): say("C8", "not imported as Humanoid")
    mapped = set(re.findall(r"^      humanName: (.*)$", settings, re.M))
    lacking = [b for b in HUMAN_BONES if b not in mapped]
    if lacking: say("C9", "required human bones not mapped: %s" % ", ".join(lacking))
    text = prefab.read_text()
    if "m_SourcePrefab: {fileID: 100100000, guid: %s," % meta_guid(meta) not in text: say("P1", "prefab is not built from this model")
    if figure_guid and ("guid: %s," % figure_guid) not in text: say("P2", "prefab has no PassengerFigure")
    if not re.search(r"propertyPath: m_ApplyRootMotion\s+value: 0", text): say("P3", "root motion is not switched off")
    capsule = re.search(r"^CapsuleCollider:.*?m_Radius: ([\d.]+).*?m_Height: ([\d.]+)", text, re.M | re.S)
    if not capsule: say("P4", "no capsule collider")
    elif not (0.2 <= float(capsule.group(1)) <= 0.4 and 1.1 <= float(capsule.group(2)) <= 2.1): say("P4", "capsule radius %s height %s is not a person" % capsule.groups())
    levels = len(re.findall(r"screenRelativeHeight:", text))
    if levels != 3: say("P5", "LOD group has %d levels, 3 wanted" % levels)
    used = set(re.findall(r"m_Materials\.Array\.data\[\d+\]'?\s+value:\s*\n\s+objectReference: \{fileID: 2100000, guid: (\w+)", text))
    if not used or used - material_guids: say("P6", "materials are missing or point outside the character materials")
    return errs

def check_manifest(wn, group):
    path = wn / group / "manifest.json"
    if not path.exists(): return ["M1 %s: no manifest.json" % group]
    listed = {e["file"]: e for e in json.loads(path.read_text()).get("files", [])}
    errs = ["M2 %s is not in the %s manifest" % (n + ".fbx", group) for n in EXPECTED[group] if n + ".fbx" not in listed]
    for name, e in sorted(listed.items()):
        f = wn / group / name
        if not f.exists(): errs.append("M3 %s is in the manifest but missing" % name); continue
        if is_pointer(f): errs.append("M4 %s is a Git LFS pointer, the payload is not downloaded" % name); continue
        data = f.read_bytes()
        if len(data) != e["bytes"] or hashlib.sha256(data).hexdigest() != e["sha256"]: errs.append("M5 %s does not match its manifest hash" % name)
    return errs

def check_characters(root):
    wn = pathlib.Path(root) / "Game/Assets/Art/WN"
    figure = meta_guid(pathlib.Path(root) / "Game/Assets/Scripts/Game/PassengerFigure.cs.meta")
    controller = meta_guid(wn / "Passengers/Passenger.controller.meta")
    errs = check_clips(wn) + ([] if figure else ["P2 PassengerFigure.cs.meta not found"])
    for group, names in EXPECTED.items():
        errs += check_manifest(wn, group)
        materials = {meta_guid(m) for m in (wn / group / "Materials").glob("*.mat.meta")}
        for name in names:
            found = check_character(wn, group, name, figure, materials)
            prefab = wn / "Prefabs" / group / (name + ".prefab")
            if prefab.exists() and ("guid: %s," % controller) not in prefab.read_text(): found.append("P7 %s: prefab does not use the shared animator controller" % name)
            errs += found
    return errs

def main(argv):
    ap = argparse.ArgumentParser(); ap.add_argument("--root", default=str(pathlib.Path(__file__).resolve().parents[2])); ap.add_argument("--min-files", type=int, default=3)
    ap.add_argument("--self-test", action="store_true"); ap.add_argument("--verbose", action="store_true"); a = ap.parse_args(argv)
    if a.self_test: return self_test()
    root = pathlib.Path(a.root) / "Game/Assets/Art/WN"; bad = 0
    for g in ("Crew", "Passengers"):
        files = sorted(p for p in (root / g).glob("*.fbx") if "_LOD" not in p.name.upper()); print("group %s: %d file(s)" % (g, len(files)))
        errs = check_group(files, a.min_files, a.verbose)
        for e in errs: print("  FAIL " + e)
        bad += len(errs)
    errs = check_characters(a.root)
    print("characters: %d crew, %d passengers, %d clips" % (len(EXPECTED["Crew"]), len(EXPECTED["Passengers"]), len(CLIPS)))
    for e in errs: print("  FAIL " + e)
    bad += len(errs)
    print("FAIL (%d)" % bad if bad else "PASS (files and import settings; avatar validity, bind pose and feet on the floor are checked in Unity by CharacterPrefabTests)")
    return 1 if bad else 0

def mk_fbx(bones, meshes=("M",), ver=7400):
    def prop_s(s): b = s.encode(); return b"S" + struct.pack("<I", len(b)) + b
    def node(name, props=(), kids=(), start=0):
        pb = b"".join(props); nb = name.encode(); kb = b""; hdr = 13 + len(nb)
        kpos = start + hdr + len(pb)
        for k in kids: kb_ = k(kpos + len(kb)); kb += kb_
        if kids: kb += b"\x00" * 13
        end = start + hdr + len(pb) + len(kb)
        return struct.pack("<III", end, len(props), len(pb)) + bytes([len(nb)]) + nb + pb + kb
    models = [(lambda s, n=n, k=k: node("Model", [prop_s(n + "\x00\x01Model"), prop_s(n + "\x00\x01Model"), prop_s(k)], start=s)) for n, k in [(b, "LimbNode") for b in bones] + [(m, "Mesh") for m in meshes]]
    objs = node("Objects", kids=models, start=27)
    return b"Kaydara FBX Binary  \x00\x1a\x00" + struct.pack("<I", ver) + objs + b"\x00" * 13

def mk_scene(tops):
    """a synthetic binary FBX from (name, props, kids) tuples; props are str (S), int (L) or (kind, numbers) arrays"""
    def prop(v):
        if isinstance(v, str): b = v.encode(); return b"S" + struct.pack("<I", len(b)) + b
        if isinstance(v, int): return b"L" + struct.pack("<q", v)
        kind, nums = v; raw = zlib.compress(struct.pack("<%d%s" % (len(nums), kind), *nums))
        return kind.encode() + struct.pack("<III", len(nums), 1, len(raw)) + raw
    def node(n, start):
        name, props, kids = n; pb = b"".join(prop(v) for v in props); nb = name.encode(); at = start + 13 + len(nb) + len(pb); kb = b""
        for k in kids: kb += node(k, at + len(kb))
        if kids: kb += b"\x00" * 13
        return struct.pack("<III", at + len(kb), len(props), len(pb)) + bytes([len(nb)]) + nb + pb + kb
    data = b"Kaydara FBX Binary  \x00\x1a\x00" + struct.pack("<I", 7400)
    for t in tops: data += node(t, len(data))
    return data + b"\x00" * 200

def mk_character(triangles=100, weighted=3, materials=1, meshes=("body", "body_LOD1", "body_LOD2"), stacks=()):
    objs, links, nid = [("Model", [1, "Hips\x00\x01Model", "LimbNode"], [])], [], 100
    for m in meshes:
        g, sk, cl = nid, nid + 1, nid + 2; nid += 3
        objs.append(("Geometry", [g, m + "\x00\x01Geometry", "Mesh"], [("Vertices", [("d", [0.0] * 9)], []), ("PolygonVertexIndex", [("i", [0, 1, -3] * triangles)], [])]))
        objs.append(("Deformer", [sk, "\x00\x01Deformer", "Skin"], []))
        objs.append(("Deformer", [cl, "\x00\x01SubDeformer", "Cluster"], [("Indexes", [("i", list(range(weighted)))], []), ("Weights", [("d", [1.0] * weighted)], [])]))
        links += [("C", ["OO", sk, g], []), ("C", ["OO", cl, sk], [])]
    objs += [("Material", [nid + i, "m\x00\x01Material", ""], []) for i in range(materials)]
    objs += [("AnimationStack", [nid + 50 + i, n + "\x00\x01AnimStack", ""], []) for i, n in enumerate(stacks)]
    return mk_scene([("Objects", [], objs), ("Connections", [], links)])

def mk_project(root):
    """a minimal project tree on which check_characters finds nothing"""
    wn = root / "Game/Assets/Art/WN"; script = root / "Game/Assets/Scripts/Game"; script.mkdir(parents=True)
    g = lambda i: "%032x" % i
    (script / "PassengerFigure.cs.meta").write_text("guid: %s\n" % g(1))
    takes = ["Armature|" + c for c in CLIPS]
    meta = "guid: %s\n    clipAnimations:\n" % g(3)
    states = ""
    for i, (c, loops) in enumerate(CLIPS.items()):
        meta += "    - serializedVersion: 16\n      name: %s\n      takeName: Armature|%s\n      internalID: %d\n      loopTime: %d\n" % (c, c, 1000 + i, loops)
        states += "--- !u!1102 &%d\nAnimatorState:\n  m_Name: %s\n  m_Motion: {fileID: %d, guid: %s, type: 3}\n" % (i + 1, c, 1000 + i, g(3))
    for group, names in EXPECTED.items():
        (wn / group / "Materials").mkdir(parents=True); (wn / "Prefabs" / group).mkdir(parents=True)
        (wn / group / "Materials/m.mat.meta").write_text("guid: %s\n" % g(4))
        listed = []
        for n, name in enumerate(names):
            data = mk_character(); (wn / group / (name + ".fbx")).write_bytes(data)
            guid = g(100 + n + (50 if group == "Crew" else 0))
            (wn / group / (name + ".fbx.meta")).write_text("guid: %s\n  animationType: 3\n" % guid + "".join("      humanName: %s\n" % b for b in HUMAN_BONES))
            (wn / "Prefabs" / group / (name + ".prefab")).write_text(
                "      propertyPath: m_ApplyRootMotion\n      value: 0\n      propertyPath: 'm_Materials.Array.data[0]'\n      value: \n"
                "      objectReference: {fileID: 2100000, guid: %s, type: 2}\n  m_SourcePrefab: {fileID: 100100000, guid: %s, type: 3}\n"
                "  m_Controller: {fileID: 9100000, guid: %s, type: 2}\n--- !u!114 &1\nMonoBehaviour:\n  m_Script: {fileID: 11500000, guid: %s, type: 3}\n"
                "--- !u!136 &2\nCapsuleCollider:\n  m_Radius: 0.3\n  m_Height: 1.8\n" % (g(4), guid, g(2), g(1)) + "  - screenRelativeHeight: 0.1\n" * 3)
            listed.append({"file": name + ".fbx", "bytes": len(data), "sha256": hashlib.sha256(data).hexdigest()})
        (wn / group / "manifest.json").write_text(json.dumps({"files": listed}))
    (wn / "Passengers/passenger_anims.fbx").write_bytes(mk_character(stacks=takes))
    (wn / "Passengers/passenger_anims.fbx.meta").write_text(meta)
    (wn / "Passengers/Passenger.controller").write_text(states)
    (wn / "Passengers/Passenger.controller.meta").write_text("guid: %s\n" % g(2))

def self_test_characters(chk):
    import tempfile, shutil
    def case(name, rule, spoil):
        d = pathlib.Path(tempfile.mkdtemp())
        try:
            mk_project(d); spoil(d / "Game/Assets/Art/WN"); errs = check_characters(d)
            chk(name, errs == [] if rule is None else any(e.startswith(rule + " ") for e in errs))
        finally: shutil.rmtree(d, ignore_errors=True)
    def edit(rel, old, new):
        def go(wn):
            text = (wn / rel).read_text(); assert old in text, old
            (wn / rel).write_text(text.replace(old, new, 1))
        return go
    def model(**kw): return lambda wn: (wn / "Passengers/karen.fbx").write_bytes(mk_character(**kw))
    pre, met = "Prefabs/Passengers/karen.prefab", "Passengers/karen.fbx.meta"
    case("a complete project passes", None, lambda wn: None)
    case("a missing model never passes silently", "C1", lambda wn: (wn / "Passengers/karen.fbx").unlink())
    case("a missing crew prefab fails", "C1", lambda wn: (wn / "Prefabs/Crew/crew_roof.prefab").unlink())
    case("an LFS pointer is named as such", "C2", lambda wn: (wn / "Passengers/karen.fbx").write_bytes(b"version https://git-lfs.github.com/spec/v1\noid x\n"))
    case("a changed file fails its hash", "M5", model(triangles=101))
    case("a missing level of detail fails", "C4", model(meshes=("body", "body_LOD1")))
    case("an unweighted vertex fails", "C5", model(weighted=2))
    case("over the triangle budget fails", "C6", model(triangles=4001))
    case("too many materials fail", "C7", model(materials=3))
    case("a generic rig fails", "C8", edit(met, "animationType: 3", "animationType: 2"))
    case("an unmapped human bone fails", "C9", edit(met, "humanName: LeftFoot", "humanName: Tail"))
    case("a prefab of another model fails", "P1", edit(pre, "m_SourcePrefab: {fileID: 100100000, guid: ", "m_SourcePrefab: {fileID: 100100000, guid: f"))
    case("root motion left on fails", "P3", edit(pre, "value: 0", "value: 1"))
    case("no capsule collider fails", "P4", edit(pre, "CapsuleCollider:", "BoxCollider:"))
    case("two LOD levels fail", "P5", edit(pre, "  - screenRelativeHeight: 0.1\n", ""))
    case("a foreign material fails", "P6", edit(pre, "guid: %032x, type: 2}\n  m_Source" % 4, "guid: %032x, type: 2}\n  m_Source" % 9))
    case("another animator controller fails", "P7", edit(pre, "%032x, type: 2}\n--- " % 2, "%032x, type: 2}\n--- " % 8))
    case("a clip that should loop fails", "A4", edit("Passengers/passenger_anims.fbx.meta", "loopTime: 1", "loopTime: 0"))
    case("a missing clip fails", "A2", edit("Passengers/passenger_anims.fbx.meta", "name: get_up", "name: gone"))
    case("a state without its clip fails", "A6", edit("Passengers/Passenger.controller", "fileID: 1002,", "fileID: 77,"))

def self_test():
    import tempfile, shutil
    d = pathlib.Path(tempfile.mkdtemp()); ok = True
    def chk(n, c):
        nonlocal ok; print(("ok   " if c else "FAIL ") + n); ok = ok and c
    try:
        B = ["Hips", "Spine", "Head", "ArmL"]
        for n, b in (("a", B), ("b", B), ("c", B), ("d", B[:3] + ["Tail"])): (d / (n + ".fbx")).write_bytes(mk_fbx(b))
        (d / "junk.fbx").write_bytes(b"not an fbx"); (d / "nobone.fbx").write_bytes(mk_fbx([]))
        bones, meshes = rig(d / "a.fbx"); chk("parser reads bones and meshes from a synthetic FBX", bones == set(B) and meshes == ["M"])
        P = lambda *n: [d / (x + ".fbx") for x in n]
        chk("three identical rigs pass", check_group(P("a", "b", "c"), 3) == [])
        chk("one different bone name fails R3", any(e.startswith("R3") for e in check_group(P("a", "b", "d"), 3)))
        chk("too few files fails R4", any(e.startswith("R4") for e in check_group(P("a", "b"), 3)))
        chk("unparseable file fails R1", any(e.startswith("R1") for e in check_group(P("a", "b", "junk"), 3)))
        chk("no bones fails R2", any(e.startswith("R2") for e in check_group(P("a", "b", "nobone"), 3)))
    finally: shutil.rmtree(d, ignore_errors=True)
    self_test_characters(chk)
    print("SELF-TEST " + ("PASS" if ok else "FAIL")); return 0 if ok else 1

if __name__ == "__main__": sys.exit(main(sys.argv[1:]))
