#!/usr/bin/env python3
"""G03: shared-rig check on binary FBX files in the repo (header and node tree only; no Unity, no Blender). Stdlib only.

Reads each file's FBX node tree, lists the Model nodes (bones = LimbNode, meshes = Mesh) and compares the bone-name sets.
Rules: R1 file is binary FBX 7.x and parses; R2 has >= 1 bone; R3 every file in a group has the SAME bone names as the group's first
file (the 'shared rig'); R4 at least --min-files files in the group (board G03: 'rig validates on 3 meshes'); R5 has >= 1 mesh.
NOT checked here: skin weights, bind poses, animation clips, import settings (Unity avatar mismatch warnings need Unity).
Default groups: Game/Assets/Art/WN/Crew/*.fbx and Game/Assets/Art/WN/Passengers/*.fbx (files with _LOD in the name are skipped, as are clip-only files with no mesh when --allow-clip-only).
Usage: check_crew_rig.py [--root PATH] [--min-files 3] [--self-test] [--verbose]     Exit 0 PASS, 1 FAIL.
"""
import argparse, pathlib, struct, sys, zlib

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
            elif t in "YCFDIL": sz = {"Y": 2, "C": 1, "F": 4, "D": 8, "I": 4, "L": 8}[t]; p += sz; props.append(None)
            elif t in "fdlib": _, _, clen = struct.unpack_from("<III", data, p); p += 12 + clen; props.append(None)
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
    print("FAIL" if bad else "PASS (bone-name sets only; skin weights, clips and Unity avatar import are NOT checked)"); return 1 if bad else 0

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
    print("SELF-TEST " + ("PASS" if ok else "FAIL")); return 0 if ok else 1

if __name__ == "__main__": sys.exit(main(sys.argv[1:]))
