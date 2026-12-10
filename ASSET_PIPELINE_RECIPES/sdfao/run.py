"""Reproduce the Fast-SDF-AO experiment: mesh -> SDF bake -> package test -> renders -> error numbers.

    python ASSET_PIPELINE_RECIPES/sdfao/run.py

Needs the toolchain under TT_TOOLCHAIN (see README.md). Writes only to Reports/asset_pipeline/sdfao
and <toolchain>/tmp/sdfao. Nothing here is a Unity integration.
"""
import gzip
import hashlib
import json
import os
import shutil
import statistics
import subprocess
import sys
import time
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parents[1] / "Tools" / "AssetPipeline"))
import wn_env  # noqa: E402

REPORT = wn_env.REPO / "Reports" / "asset_pipeline" / "sdfao"
UPSTREAM = wn_env.SRC / "Fast-SDF-AO"
NODE_DIR = wn_env.TOOLCHAIN / "sdfao-node"
W64 = wn_env.TOOLCHAIN / "w64devkit" / "2.12.0" / "w64devkit" / "bin"
WORK = wn_env.TOOLCHAIN / "tmp" / "sdfao"

LO, SPAN = [-7.5, -7.5, -0.5], [15.0, 15.0, 6.0]
GRIDS = {"coarse": [80, 80, 32], "medium": [120, 120, 48], "fine": [160, 160, 64], "xfine": [240, 240, 96]}
MAIN = "fine"
RADIUS = 1.12
BUS = {"center": [-4.6, 0.5, 1.65], "half": [1.25, 3.5, 1.3]}
VIEWS = {
    "corner": {"position": [-8.5, -9.0, 6.0], "target": [0.8, 0.8, 0.9]},
    "shelter": {"position": [-3.6, -5.0, 2.0], "target": [0.4, -0.9, 1.0]},
    "bus": {"position": [-10.0, -7.5, 3.8], "target": [-2.6, 0.2, 0.8]},
}


def run(cmd, env, **kw):
    done = subprocess.run([str(c) for c in cmd], env=env, capture_output=True, text=True,
                          encoding="utf-8", errors="replace", **kw)
    if done.returncode:
        raise RuntimeError(f"{cmd[0]} exit {done.returncode}\n{done.stdout}\n{done.stderr}")
    return done.stdout


def scrub(text):
    """Replace local paths in anything that gets committed."""
    for path, tag in ((UPSTREAM, "<upstream>"), (wn_env.TOOLCHAIN, "<toolchain>"), (wn_env.REPO, "<repo>")):
        for form in (str(path).replace("\\", "\\\\"), path.as_posix(), str(path)):
            text = text.replace(form, tag)
    return text.replace(str(Path.home()), "<home>").replace(Path.home().as_posix(), "<home>")


def package_test(env, log_name):
    done = subprocess.run(["node", str(UPSTREAM / "test" / "package.test.mjs")], env=env, cwd=WORK,
                          capture_output=True, text=True, encoding="utf-8", errors="replace")
    (REPORT / log_name).write_text(scrub(done.stdout + done.stderr)[:6000], encoding="utf-8")
    return {"exit_code": done.returncode, "passed": done.returncode == 0
            and "All package Node tests PASSED!" in done.stdout, "log": log_name}


def read_obj(path):
    verts, tris, names, name = [], [], [], None
    for line in path.read_text().splitlines():
        p = line.split()
        if not p:
            continue
        if p[0] == "v":
            verts.append([float(x) for x in p[1:4]])
        elif p[0] == "o":
            name = p[1]
        elif p[0] == "f":
            idx = [int(x.split("/")[0]) - 1 for x in p[1:]]
            for k in range(1, len(idx) - 1):  # faces here are triangles, quads or convex caps
                tris.append([idx[0], idx[k], idx[k + 1]])
                names.append(name)
    return np.array(verts), np.array(tris), names


def object_colors(script):
    """Part colours from the .sculta source (mat() colours are defined once per material name)."""
    import re
    mats, parts = {}, {}
    for line in script.read_text().splitlines():
        m = re.search(r'^(\w+) = .*mat\("(\w+)"(?:, color=\(([^)]*)\))?', line)
        if m:
            parts[m[1]] = m[2]
            if m[3]:
                mats[m[2]] = [float(x) for x in m[3].split(",")]
    return {part: mats[mat] for part, mat in parts.items()}


def write_yup_vcol(path, verts, tris, names, colors):
    """The upstream WebGPU demo assumes a Y-up OBJ; it also honours 'v x y z r g b'."""
    lines, n = [], 0
    for tri, name in zip(tris, names):
        for i in tri:
            x, y, z = verts[i]
            lines.append("v %.6f %.6f %.6f %.3f %.3f %.3f" % (x, z, -y, *colors[name]))
        lines.append(f"f {n + 1} {n + 2} {n + 3}")
        n += 3
    path.write_text("\n".join(lines) + "\n")


def point_tri_distance(points, tri):
    """Exact unsigned distance from each point to the nearest triangle (brute force, Ericson)."""
    a, b, c = tri[:, 0], tri[:, 1], tri[:, 2]
    ab, ac, bc = b - a, c - a, c - b
    n = np.cross(ab, ac)
    nn = (n * n).sum(1)
    keep = nn > 1e-18
    a, b, c, ab, ac, bc, n, nn = (v[keep] for v in (a, b, c, ab, ac, bc, n, nn))
    best = np.empty(len(points))
    for s in range(0, len(points), 256):
        p = points[s:s + 256, None, :]
        pa, pb, pc = p - a, p - b, p - c
        plane = (pa * n).sum(2)
        inside = ((np.cross(ab, pa) * n).sum(2) >= 0) & ((np.cross(bc, pb) * n).sum(2) >= 0) & \
                 ((np.cross(-ac, pc) * n).sum(2) >= 0)
        face = plane ** 2 / nn

        def seg(pv, e):
            t = np.clip((pv * e).sum(2) / (e * e).sum(1), 0, 1)
            d = pv - t[..., None] * e
            return (d * d).sum(2)

        edge = np.minimum(np.minimum(seg(pa, ab), seg(pb, bc)), seg(pc, -ac))
        best[s:s + 256] = np.sqrt(np.where(inside, face, edge).min(1))
    return best


def trilinear(field, dims, points):
    """GL_LINEAR sampling of a voxel-centred grid (x fastest)."""
    nx, ny, nz = dims
    vol = field.reshape(nz, ny, nx)
    g = (points - LO) / SPAN * dims - 0.5
    g = np.clip(g, 0, np.array(dims) - 1.000001)
    i = g.astype(int)
    f = g - i
    out = np.zeros(len(points))
    for dz in (0, 1):
        for dy in (0, 1):
            for dx in (0, 1):
                w = (f[:, 0] if dx else 1 - f[:, 0]) * (f[:, 1] if dy else 1 - f[:, 1]) * (f[:, 2] if dz else 1 - f[:, 2])
                out += w * vol[i[:, 2] + dz, i[:, 1] + dy, i[:, 0] + dx]
    return out


def box_triangles(center, half):
    c, h = np.array(center), np.array(half)
    v = np.array([[x, y, z] for x in (-1, 1) for y in (-1, 1) for z in (-1, 1)]) * h + c
    quads = [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)]
    return np.array([[v[q[0]], v[q[i]], v[q[i + 1]]] for q in quads for i in (1, 2)])


def reference_ao(tracer, env, tris, pos, nrm, rays=256):
    """Unblocked share of cosine-weighted directions within RADIUS, by exact ray/triangle tests."""
    k = np.arange(rays)
    r, phi = np.sqrt((k + 0.5) / rays), k * 2.399963229728653
    local = np.stack([r * np.cos(phi), r * np.sin(phi), np.sqrt(1 - r * r)], 1)
    rng = np.random.default_rng(7)
    spin = rng.uniform(0, 2 * np.pi, len(pos))
    up = np.where(np.abs(nrm[:, 2:3]) < 0.99, [0, 0, 1], [1, 0, 0])
    t = np.cross(up, nrm)
    t /= np.linalg.norm(t, axis=1, keepdims=True)
    b = np.cross(nrm, t)
    t, b = (t * np.cos(spin)[:, None] + b * np.sin(spin)[:, None], b * np.cos(spin)[:, None] - t * np.sin(spin)[:, None])
    out = np.empty(len(pos))
    tris.astype(np.float32).tofile(WORK / "ref_tris.f32")
    for s in range(0, len(pos), 4000):
        e = min(len(pos), s + 4000)
        d = (local[None, :, 0:1] * t[s:e, None] + local[None, :, 1:2] * b[s:e, None] + local[None, :, 2:3] * nrm[s:e, None])
        o = np.broadcast_to((pos[s:e] + nrm[s:e] * 0.001)[:, None], d.shape)
        buf = np.concatenate([o, d, np.full(d.shape[:2] + (1,), RADIUS)], 2).astype(np.float32)
        buf.tofile(WORK / "ref_rays.f32")
        run([tracer, WORK / "ref_tris.f32", WORK / "ref_rays.f32", WORK / "ref_hits.u8"], env)
        hits = np.fromfile(WORK / "ref_hits.u8", np.uint8).reshape(e - s, rays)
        out[s:e] = 1 - hits.mean(1)
    return out


def label(img, text):
    img = img.convert("RGB")
    d = ImageDraw.Draw(img)
    font = ImageFont.load_default(size=22)
    d.rectangle([0, 0, d.textlength(text, font=font) + 20, 34], fill=(0, 0, 0))
    d.text((10, 5), text, fill=(255, 255, 255), font=font)
    return img


def grid(path, cells, cols, size=(640, 360)):
    rows = (len(cells) + cols - 1) // cols
    sheet = Image.new("RGB", (size[0] * cols, size[1] * rows), (0, 0, 0))
    for i, (img, text) in enumerate(cells):
        sheet.paste(label(img.resize(size, Image.LANCZOS), text), ((i % cols) * size[0], (i // cols) * size[1]))
    sheet.save(path, optimize=True)


def main():
    REPORT.mkdir(parents=True, exist_ok=True)
    WORK.mkdir(parents=True, exist_ok=True)
    env = wn_env.env()
    env.update(TEMP=str(WORK), TMP=str(WORK))  # the upstream CLI caches its compiled baker in os.tmpdir()
    env["PATH"] = str(W64) + os.pathsep + env["PATH"]  # this process tree only
    env["CXX"] = str(W64 / "c++.exe")
    metrics = {"upstream_commit": run(["git", "-C", UPSTREAM, "rev-parse", "HEAD"], env).strip(),
               "compiler": run([env["CXX"], "--version"], env).splitlines()[0],
               "node": run(["node", "--version"], env).strip(), "cpu_threads": os.cpu_count()}

    # 1. Mesh
    obj = REPORT / "street_corner.obj"
    run([wn_env.binary("sculta"), "eval", "--scene", "--out", obj, "--render", REPORT / "sculta_preview.png",
         HERE / "street_corner.sculta"], env)
    verts, faces, names = read_obj(obj)
    tri = verts[faces]
    colors = object_colors(HERE / "street_corner.sculta")
    shutil.copy(obj, WORK / "street_corner.obj")
    write_yup_vcol(WORK / "street_corner_yup_vcol.obj", verts, faces, names, colors)
    metrics["mesh"] = {"triangles": len(faces), "objects": len(set(names)),
                       "bbox": [verts.min(0).tolist(), verts.max(0).tolist()], "obj_bytes": obj.stat().st_size}

    # 2a. Stock upstream CLI (compiles the baker itself): record what it does on Windows
    baker = UPSTREAM / "bin" / "bake-sdf.mjs"
    exe = WORK / "fast-sdf-ao-bake.exe"
    exe.unlink(missing_ok=True)
    t0 = time.perf_counter()
    stats = json.loads(run(["node", baker, "--obj", obj, "--lo", *LO, "--span", *SPAN, "--res", 32,
                            "--validate", 200, "--out", WORK / "stock.f32"], env))
    metrics["stock_windows"] = {
        "first_call_compile_plus_32cube_s": round(time.perf_counter() - t0, 2),
        "validate": stats["validate"], "expected_file_bytes": 32 ** 3 * 4,
        "actual_file_bytes": (WORK / "stock.f32").stat().st_size,
        "package_test": package_test(env, "package_test_stock_windows.txt")}

    # 2b. Rebuild into the CLI's cache with the binary-mode shim (upstream source unchanged)
    run([env["CXX"], "-O3", "-std=c++17", "-pthread", UPSTREAM / "tools" / "bake_sdf.cpp",
         HERE / "win_binmode.cpp", "-o", exe], env)
    metrics["bake"] = {}
    for name, dims in GRIDS.items():
        out = WORK / f"{name}.f16"
        args = ["node", baker, "--obj", obj, "--lo", *LO, "--span", *SPAN, "--res-xyz", *dims,
                "--clip", 1.5, "--reach", RADIUS, "--f16", "--out", out]
        walls, totals = [], []
        for _ in range(5):
            t0 = time.perf_counter()
            stats = json.loads(run(args, env))
            walls.append((time.perf_counter() - t0) * 1000)
            totals.append(stats["ms"]["total"])
        checked = json.loads(run(args + ["--validate", 2000], env))
        raw = out.read_bytes()
        assert len(raw) == 2 * dims[0] * dims[1] * dims[2], f"{name}: bad file size {len(raw)}"
        metrics["bake"][name] = {
            "dims": dims, "voxel_m": [round(SPAN[i] / dims[i], 4) for i in range(3)],
            "bake_ms_median_of_5": round(statistics.median(totals), 1),
            "cli_wall_ms_median_of_5": round(statistics.median(walls), 1),
            "validate": checked["validate"], "bytes": len(raw), "gzip_bytes": len(gzip.compress(raw, 9, mtime=0)),
            "sha256": hashlib.sha256(raw).hexdigest()}
        (REPORT / f"bake_{name}.json").write_text(json.dumps(checked, indent=1) + "\n")
    shutil.copy(WORK / f"{MAIN}.f16", WORK / "street_corner.f16")
    (REPORT / "street_corner_160x160x64.f16.gz").write_bytes(gzip.compress((WORK / f"{MAIN}.f16").read_bytes(), 9, mtime=0))

    # 3. Upstream package test, with the shimmed baker in the CLI cache
    metrics["package_test_with_shim"] = package_test(env, "package_test.txt")

    # 4. Render
    (WORK / "config.json").write_text(json.dumps({"lo": LO, "span": SPAN, "dims": GRIDS[MAIN], "colors": colors,
                                                  "bus": BUS, "views": VIEWS}))
    for old in WORK.glob("*.png"):
        old.unlink()
    run(["node", HERE / "render.mjs", UPSTREAM, NODE_DIR, WORK], env, timeout=900)
    metrics["render"] = json.loads((WORK / "render.json").read_text(encoding="utf-8"))

    # 5. Error against an exact ray-traced reference (256 rays per sampled pixel)
    tracer = WORK / "trace_tris.exe"
    run([env["CXX"], "-O3", "-std=c++17", "-pthread", UPSTREAM / "tools" / "trace_tris.cpp", "-o", tracer], env)
    rng = np.random.default_rng(1)
    metrics["ao_error"], masks = {"reference_rays_per_pixel": 256}, {}
    tap_points = []
    for view in VIEWS:
        load = lambda k: np.fromfile(WORK / f"{view}_{k}.f32", np.float32).astype(np.float64)
        pos, nrm = load("position").reshape(-1, 3), load("normal").reshape(-1, 3)
        hit = np.flatnonzero(np.linalg.norm(nrm, axis=1) > 0.5)
        pick = np.sort(rng.choice(hit, min(10000, len(hit)), replace=False))
        scene = np.concatenate([tri, box_triangles(**BUS)]) if view == "bus" else tri
        ref = reference_ao(tracer, env, scene, pos[pick], nrm[pick])
        full = np.ones(len(pos))
        entry = {"pixels": len(pick), "reference_mean_ao": float(ref.mean())}
        methods = {"ao_off": np.ones(len(pos)), "four_tap": load("fourTap"), "traced_64f": load("traced")}
        if view == "bus":
            methods["four_tap_plus_analytic_bus"] = load("mover")
        near = None
        if view == "bus":
            gap = np.abs(pos[pick] - BUS["center"]) - BUS["half"]
            near = (np.linalg.norm(np.maximum(gap, 0), axis=1) < RADIUS) & (gap.max(1) > 0.01)
            entry["pixels_near_bus"] = int(near.sum())
        for name, values in methods.items():
            err = values[pick] - ref
            entry[name] = {"mae": float(np.abs(err).mean()), "bias": float(err.mean()),
                           "p95_abs": float(np.percentile(np.abs(err), 95))}
            if near is not None:
                entry[name]["mae_near_bus"] = float(np.abs(err[near]).mean())
        metrics["ao_error"][view] = entry
        # full-frame reference image for the mask comparison
        all_ref = reference_ao(tracer, env, scene, pos[hit], nrm[hit], rays=64)  # images only
        full[hit] = all_ref
        masks[view] = {k: v.copy() for k, v in methods.items()}
        masks[view]["reference"] = full
        for k, v in masks[view].items():
            v[np.linalg.norm(nrm, axis=1) <= 0.5] = 1.0
        if view != "bus":
            some = rng.choice(hit, 2000, replace=False)
            for frac in (0.142857, 0.428571, 0.714286, 1.0):
                tap_points.append(pos[some] + nrm[some] * frac * RADIUS)

    # 6. SDF interpolation error at the 4-tap sample positions, vs brute-force unsigned distance
    points = np.concatenate(tap_points)
    points = points[((points > np.array(LO)) & (points < np.add(LO, SPAN))).all(1)]
    exact = point_tri_distance(points, tri)
    inreach = exact < RADIUS
    metrics["sdf_sample_error"] = {"points": int(inreach.sum())}
    for name, dims in GRIDS.items():
        field = np.fromfile(WORK / f"{name}.f16", np.float16).astype(np.float64)
        err = np.abs(np.abs(trilinear(field, dims, points[inreach])) - exact[inreach])
        metrics["sdf_sample_error"][name] = {"mean_mm": round(float(err.mean()) * 1000, 2),
                                             "p95_mm": round(float(np.percentile(err, 95)) * 1000, 2),
                                             "max_mm": round(float(err.max()) * 1000, 1)}

    # 7. Contact sheets
    img = lambda n: Image.open(WORK / n)
    grid(REPORT / "ao_off_vs_on.png", [
        (img("beauty_off.png"), "AO off"), (img("beauty_on.png"), "SDF AO on (4-tap, WebGL2)"),
        (img("beauty_shelter_off.png"), "AO off"), (img("beauty_shelter_on.png"), "SDF AO on (4-tap, WebGL2)")], 2)
    mask = lambda v, k: Image.fromarray(np.flipud((np.clip(masks[v][k], 0, 1) * 255).astype(np.uint8).reshape(360, 640)))
    titles = {"reference": "ray-traced reference", "four_tap": "4-tap", "traced_64f": "Traced, 64 frames",
              "four_tap_plus_analytic_bus": "4-tap + analytic bus (ours)"}
    grid(REPORT / "ao_masks_vs_reference.png",
         [(mask(v, k), f"{v}: {titles[k]}") for v in ("corner", "shelter") for k in ("reference", "four_tap", "traced_64f")], 3)
    grid(REPORT / "moving_bus.png",
         [(img("beauty_bus_on.png"), "bus not in SDF: receives AO, casts none")] +
         [(mask("bus", k), titles[k]) for k in ("reference", "four_tap", "four_tap_plus_analytic_bus")], 2)
    if (WORK / "tsl_on.png").exists():
        grid(REPORT / "webgpu_tsl_off_vs_on.png",
             [(img("tsl_off.png"), "WebGPU: AO off"), (img("tsl_on.png"), "WebGPU: TSL aoNode on")], 2)
    demo = sorted(WORK.glob("demo_*.png"))
    if demo:
        titles = {"demo_final": "final", **{f"demo_{k}": v for k, v in metrics["render"].get("demoViews", {}).items()}}
        grid(REPORT / "webgpu_demo_gi.png", [(Image.open(p), titles.get(p.stem, p.stem)) for p in demo], 2)

    text = scrub(json.dumps(metrics, indent=2))
    (REPORT / "metrics.json").write_text(text + "\n", encoding="utf-8")
    print(text)


if __name__ == "__main__":
    main()
