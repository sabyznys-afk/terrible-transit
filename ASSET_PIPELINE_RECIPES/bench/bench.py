"""Regenerate ASSET_PIPELINE_BENCHMARKS.md: Sculta vs Blender Python, and Goal Planner vs separate CLIs.

<toolchain>/venv-bench/Scripts/python.exe ASSET_PIPELINE_RECIPES/bench/bench.py

Run with any Python 3.10+; without tiktoken the token columns become a labelled chars/4 ESTIMATE.
Writes the markdown table, Reports/asset_pipeline/bench/results.json, GLBs and preview PNGs.
"""
import ast
import hashlib
import json
import os
import platform
import shutil
import statistics
import struct
import subprocess
import sys
import time
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.dont_write_bytecode = True
sys.path.insert(0, str(HERE.parents[1] / "Tools" / "AssetPipeline"))
import wn_env  # noqa: E402
import planner_run  # noqa: E402

REPO = wn_env.REPO
OUT = REPO / "Reports" / "asset_pipeline" / "bench"
WORK = wn_env.TOOLCHAIN / "tmp" / "bench-work"
ASSETS = ("seat", "wheel", "shelter")
RUNS = 5
BOUNDS_TOL = 0.01
POSTER = "poster.png"

os.environ.setdefault("TIKTOKEN_CACHE_DIR", str(wn_env.TOOLCHAIN / "tiktoken-cache"))
try:
    import tiktoken
    ENCODING = tiktoken.get_encoding("o200k_base")
    TOKEN_LABEL = "o200k tokens"
except Exception:  # not installed or vocabulary unavailable
    ENCODING = None
    TOKEN_LABEL = "tokens (chars/4 ESTIMATE)"


def tokens(text):
    return len(ENCODING.encode(text)) if ENCODING else round(len(text) / 4)


def size(text):
    return {"chars": len(text), "tokens": tokens(text)}


def read(path):
    return Path(path).read_text(encoding="utf-8").replace("\r\n", "\n")


def write(path, text):
    Path(path).write_text(text, encoding="utf-8", newline="\n")


def run(command, cwd):
    start = time.perf_counter()
    done = subprocess.run(command, cwd=cwd, env=wn_env.env(), capture_output=True, text=True,
                          encoding="utf-8", errors="replace", timeout=600)
    seconds = time.perf_counter() - start
    if done.returncode:
        raise RuntimeError(f"{command[0]} exit {done.returncode}\n{done.stdout[-2000:]}\n{done.stderr[-2000:]}")
    return seconds, done.stdout + done.stderr


def median(values):
    return round(statistics.median(values), 3)


# ---------------------------------------------------------------- bpy standalone generation
def standalone(body_path):
    """Inline only the bpy_lib functions and imports the body uses, so the standalone count is not padded."""
    lib_text = read(HERE / "bpy_lib.py")
    body = read(body_path).replace("from bpy_lib import *\n", "").lstrip("\n")
    tree = ast.parse(lib_text)
    functions = {n.name: n for n in tree.body if isinstance(n, ast.FunctionDef)}

    def names(node):
        return {n.id for n in ast.walk(node) if isinstance(n, ast.Name)}

    used, pending = set(), names(ast.parse(body))
    while pending:
        name = pending.pop()
        if name not in used:
            used.add(name)
            if name in functions:
                pending |= names(functions[name])
    lines = []
    for node in tree.body:
        if isinstance(node, (ast.Import, ast.ImportFrom)):
            keep = [a.name for a in node.names if a.name in used]
            if keep:
                prefix = f"from {node.module} import " if isinstance(node, ast.ImportFrom) else "import "
                lines.append(prefix + ", ".join(keep))
    helpers = [ast.get_source_segment(lib_text, f) for n, f in functions.items() if n in used]
    return "\n".join(lines) + "\n\n\n" + "\n\n\n".join(helpers) + "\n\n\n" + body


# ---------------------------------------------------------------- neutral GLB analysis
def glb_chunks(path):
    data = Path(path).read_bytes()
    length = struct.unpack_from("<I", data, 12)[0]
    gltf = json.loads(data[20:20 + length])
    return gltf, data[28 + length:]


def accessor(gltf, blob, index):
    a = gltf["accessors"][index]
    view = gltf["bufferViews"][a["bufferView"]]
    code = {5121: "B", 5123: "H", 5125: "I", 5126: "f"}[a["componentType"]]
    count = {"SCALAR": 1, "VEC3": 3}[a["type"]]
    item = struct.calcsize(code) * count
    stride = view.get("byteStride", item)
    start = view.get("byteOffset", 0) + a.get("byteOffset", 0)
    return [struct.unpack_from("<" + code * count, blob, start + i * stride) for i in range(a["count"])]


def transform(node, p):
    x, y, z = (c * s for c, s in zip(p, node.get("scale", (1, 1, 1))))
    qx, qy, qz, qw = node.get("rotation", (0, 0, 0, 1))
    tx, ty, tz = 2 * (qy * z - qz * y), 2 * (qz * x - qx * z), 2 * (qx * y - qy * x)
    out = (x + qw * tx + qy * tz - qz * ty, y + qw * ty + qz * tx - qx * tz, z + qw * tz + qx * ty - qy * tx)
    return tuple(c + t for c, t in zip(out, node.get("translation", (0, 0, 0))))


def analyse(path):
    """Per-node world bounds (Z-up), triangles, closed-manifold check, volume and PBR factors."""
    gltf, blob = glb_chunks(path)
    parts = {}

    def visit(index, chain):
        node = gltf["nodes"][index]
        chain = [node] + chain
        if "mesh" in node:
            weld, edges, points, tris, volume, degenerate, materials = {}, {}, [], 0, 0.0, 0, []
            for primitive in gltf["meshes"][node["mesh"]]["primitives"]:
                positions = []
                for p in accessor(gltf, blob, primitive["attributes"]["POSITION"]):
                    for parent in chain:
                        p = transform(parent, p)
                    positions.append((p[0], -p[2], p[1]))  # glTF Y-up -> engine Z-up
                points += positions
                ids = [weld.setdefault(tuple(round(c, 5) for c in p), len(weld)) for p in positions]
                flat = [i[0] for i in accessor(gltf, blob, primitive["indices"])]
                for t in range(0, len(flat), 3):
                    tri = flat[t:t + 3]
                    a, b, c = (positions[i] for i in tri)
                    volume += (a[0] * (b[1] * c[2] - b[2] * c[1]) - a[1] * (b[0] * c[2] - b[2] * c[0])
                               + a[2] * (b[0] * c[1] - b[1] * c[0])) / 6
                    tris += 1
                    v = [ids[i] for i in tri]
                    if len(set(v)) < 3:
                        degenerate += 1
                        continue
                    for edge in ((v[0], v[1]), (v[1], v[2]), (v[2], v[0])):
                        edges[edge] = edges.get(edge, 0) + 1
                m = gltf["materials"][primitive["material"]] if "material" in primitive else {}
                pbr = m.get("pbrMetallicRoughness", {})
                materials.append({"name": m.get("name"), "base": pbr.get("baseColorFactor", [1, 1, 1, 1]),
                                  "metallic": pbr.get("metallicFactor", 1), "roughness": pbr.get("roughnessFactor", 1),
                                  "alphaMode": m.get("alphaMode", "OPAQUE"), "doubleSided": m.get("doubleSided", False)})
            bad = sum(1 for (a, b), n in edges.items() if n != 1 or edges.get((b, a)) != 1)
            parts[node["name"]] = {
                "min": [round(min(p[i] for p in points), 4) for i in range(3)],
                "max": [round(max(p[i] for p in points), 4) for i in range(3)],
                "tris": tris, "bad_edges": bad, "degenerate_tris": degenerate,
                "watertight": bad == 0, "volume": round(volume, 6), "materials": materials}
        for child in node.get("children", []):
            visit(child, chain)

    for root in gltf["scenes"][gltf.get("scene", 0)]["nodes"]:
        visit(root, [])
    return parts


def compare(a, b):
    result = {"same_part_names": sorted(a) == sorted(b), "max_bounds_delta_m": 0.0, "max_material_delta": 0.0,
              "material_flags_equal": True, "max_volume_delta_pct": 0.0, "worst_bounds_part": None}
    for name in set(a) & set(b):
        x, y = a[name], b[name]
        delta = max(abs(i - j) for key in ("min", "max") for i, j in zip(x[key], y[key]))
        if delta >= result["max_bounds_delta_m"]:
            result["max_bounds_delta_m"], result["worst_bounds_part"] = round(delta, 4), name
        m, n = x["materials"][0], y["materials"][0]
        factors = [abs(i - j) for i, j in zip(m["base"], n["base"])]
        factors += [abs(m[k] - n[k]) for k in ("metallic", "roughness")]
        result["max_material_delta"] = round(max(result["max_material_delta"], *factors), 4)
        result["material_flags_equal"] &= all(m[k] == n[k] for k in ("name", "alphaMode", "doubleSided"))
        volume = abs(x["volume"] - y["volume"]) / max(abs(x["volume"]), 1e-9) * 100
        result["max_volume_delta_pct"] = round(max(result["max_volume_delta_pct"], volume), 2)
    result["within_1cm"] = result["same_part_names"] and result["max_bounds_delta_m"] <= BOUNDS_TOL
    return result


# ---------------------------------------------------------------- part 1: assets
def bench_assets():
    sculta, blender = wn_env.binary("sculta"), wn_env.blender()
    generated = OUT / "generated"
    generated.mkdir(parents=True, exist_ok=True)
    timer = ("--python-expr", "import time,builtins; builtins.T0=time.perf_counter()")
    report = ("--python-expr", "import time,builtins; print('SCRIPT_SECONDS', time.perf_counter()-builtins.T0)")
    base = [blender, "--background", "--factory-startup", "--python-exit-code", "1"]
    startup = [run(base + ["--python-expr", "pass"], WORK)[0] for _ in range(RUNS + 1)][1:]
    rows = {}
    for asset in ASSETS:
        script = generated / f"{asset}_bpy_standalone.py"
        write(script, standalone(HERE / f"{asset}_bpy.py"))
        glb_s, glb_b = OUT / f"{asset}_sculta.glb", OUT / f"{asset}_blender.glb"
        s_cmd = [sculta, "eval", "--scene", "--out", str(glb_s), str(HERE / f"{asset}.sculta")]
        b_cmd = base + [*timer, "--python", str(script), *report, "--", str(glb_b)]
        s_times, b_times, inner = [], [], []
        for index in range(RUNS + 1):  # run 0 is a discarded warm-up
            s_seconds, s_output = run(s_cmd, WORK)
            b_seconds, b_output = run(b_cmd, WORK)
            if index:
                s_times.append(s_seconds)
                b_times.append(b_seconds)
                inner.append(float(b_output.split("SCRIPT_SECONDS")[1].split()[0]))
        a, b = analyse(glb_s), analyse(glb_b)
        for glb in (glb_s, glb_b):
            run([wn_env.binary("jolteon"), "render", str(glb), "--res", "384x384", "--mode", "fast",
                 "--env", "studio_3point", "--out", str(OUT / (glb.stem + ".png"))], WORK)
        rows[asset] = {
            "source": {"sculta": size(read(HERE / f"{asset}.sculta")), "bpy_standalone": size(read(script)),
                       "bpy_with_lib": size(read(HERE / f"{asset}_bpy.py"))},
            "run_output": {"sculta": size(s_output), "blender": size(b_output)},
            "seconds": {"sculta": median(s_times), "blender": median(b_times), "blender_script_only": median(inner),
                        "sculta_runs": [round(t, 3) for t in s_times], "blender_runs": [round(t, 3) for t in b_times]},
            "mesh": {key: {"parts": len(v), "tris": sum(p["tris"] for p in v.values()),
                           "watertight_parts": sum(p["watertight"] for p in v.values()),
                           "glb_bytes": glb.stat().st_size, "per_part": v}
                     for key, v, glb in (("sculta", a, glb_s), ("blender", b, glb_b))},
            "equivalence": compare(a, b)}
        print(asset, rows[asset]["seconds"]["sculta"], rows[asset]["seconds"]["blender"], rows[asset]["equivalence"])
    return rows, median(startup)


def spec_sizes():
    def spec(engine, *extra):
        return size(run([wn_env.binary(engine), "spec", *extra], WORK)[1])
    lib = read(HERE / "bpy_lib.py")
    signatures = "\n".join(line for line in lib.splitlines() if line.startswith("def ")) + "\n"
    return {"sculta spec": spec("sculta"), "sculta spec --topic scene": spec("sculta", "--topic", "scene"),
            "sculta spec --topic curves": spec("sculta", "--topic", "curves"),
            "sculta SKILL.md": size(read(wn_env.SRC / "sculta" / "SKILL.md")),
            "hullyeah spec": spec("hullyeah"), "jolteon spec": spec("jolteon"),
            "bpy_lib.py (whole helper file)": size(lib), "bpy_lib.py signatures only": size(signatures)}


# ---------------------------------------------------------------- part 2: planner vs CLIs
HULL = 'part = load("{src}") | weld(preserve_parts=true) | fix_normals() | decompose(max_hulls=4)\n'
JOLT = ('import("{src}")\ncamera(fov=36) | frame(fill=0.7,az=32,el=20)\nenv("studio_3point")\n'
        'render(engine="fast",res=(256,256),tone="agx")\n')
LEAF_EDIT = ("az=32", "az=60")  # camera only
ROOT_EDIT = ("cyl(0.022,0.03", "cyl(0.024,0.03")  # nut radius, changes geometry


def chain_request():
    return {"goals": ["poster"], "products": {
        "shape": {"engine": "sculta", "code": read(HERE / "wheel.sculta"), "output": "shape.glb"},
        "cond": {"engine": "hullyeah", "code": HULL.format(src="${shape}"), "output": "cond.glb"},
        "poster": {"engine": "jolteon", "code": JOLT.format(src="${cond}"), "output": POSTER,
                   "png_size": [256, 256]}}}


def compact(value):
    return json.dumps(value, separators=(",", ":"))


def sha(path):
    return hashlib.sha256(Path(path).read_bytes()).hexdigest()


def achieve(gateway, arguments):
    """One achieve call: seconds, the text an MCP client would show the agent, parsed receipt."""
    start = time.perf_counter()
    result = gateway.rpc("tools/call", {"name": "achieve", "arguments": arguments})
    seconds = time.perf_counter() - start
    text = "".join(part.get("text", "") for part in result.get("content", []))
    if result.get("isError"):
        raise RuntimeError(text)
    return seconds, text, result.get("structuredContent") or json.loads(text)


def bench_session():
    request = chain_request()
    leaf = dict(request["products"]["poster"])
    leaf["code"] = leaf["code"].replace(*LEAF_EDIT)
    root = dict(request["products"]["shape"])
    assert ROOT_EDIT[0] in root["code"]
    root["code"] = root["code"].replace(*ROOT_EDIT)
    steps = {  # order matters: each step revises the state left by the previous one
        "cold": request,
        "repeat (full request resent)": request,
        "repeat (goals only)": {"goals": ["poster"], "receipt": "changed"},
        "leaf edit (camera)": {"goals": ["poster"], "products": {"poster": leaf}, "receipt": "changed"},
        "root edit (geometry)": {"goals": ["poster"], "products": {"shape": root}, "receipt": "changed"}}
    session = wn_env.TOOLCHAIN / "tmp" / "planner-sessions"
    session.mkdir(parents=True, exist_ok=True)
    samples = {name: {"seconds": []} for name in steps}
    schema = None
    for _ in range(RUNS):
        gateway = planner_run.Gateway(session)
        try:
            if schema is None:
                schema = size(compact(gateway.rpc("tools/list", {})["tools"]))
            for name, arguments in steps.items():
                seconds, text, receipt = achieve(gateway, arguments)
                entry = samples[name]
                entry["seconds"].append(seconds)
                entry["request"], entry["response"] = size(compact(arguments)), size(text)
                entry["ran"] = receipt.get("ran")
                if name == "cold":
                    poster = receipt["products"]["poster"]
                    path = Path(next(iter(poster["files"].values())))
                    path = path if path.is_absolute() else Path(receipt["directory"]) / path
                    shutil.copyfile(path, OUT / "planner" / POSTER)
        finally:
            gateway.close()
    for entry in samples.values():
        entry["runs"] = [round(v, 3) for v in entry["seconds"]]
        entry["seconds"] = median(entry["seconds"])
    return samples, schema


def bench_clis():
    folder = WORK / "chain"
    folder.mkdir(parents=True, exist_ok=True)
    originals = {"wheel.sculta": read(HERE / "wheel.sculta"), "wheel.hull": HULL.format(src="shape.glb"),
                 "wheel.jolt": JOLT.format(src="cond.glb")}
    commands = {"sculta": ["sculta", "eval", "--scene", "--out", "shape.glb", "wheel.sculta"],
                "hullyeah": ["hullyeah", "eval", "--glb", "cond.glb", "wheel.hull"],
                "jolteon": ["jolteon", "eval", "wheel.jolt", "--out", POSTER]}
    edits = {"cold": None, "repeat": None, "leaf edit (camera)": ("wheel.jolt", LEAF_EDIT),
             "root edit (geometry)": ("wheel.sculta", ROOT_EDIT)}
    samples = {name: {"seconds": []} for name in edits}
    poster_hash = None
    for _ in range(RUNS):
        for name, text in originals.items():
            write(folder / name, text)
        for name, edit in edits.items():
            visible_in = "".join(originals.values()) if name == "cold" else ""
            if edit:
                file, (old, new) = edit
                write(folder / file, read(folder / file).replace(old, new))
                visible_in += file + old + new  # what a text-edit tool call carries
            engines = ["jolteon"] if name.startswith("leaf") else list(commands)
            total, visible_out = 0.0, ""
            for engine in engines:
                command = commands[engine]
                visible_in += " ".join(command) + "\n"
                seconds, output = run([wn_env.binary(engine), *command[1:]], folder)
                total += seconds
                visible_out += output
            entry = samples[name]
            entry["seconds"].append(total)
            entry["request"], entry["response"] = size(visible_in), size(visible_out)
            entry["ran"] = engines
            if name == "cold":
                poster_hash = sha(folder / POSTER)
    for entry in samples.values():
        entry["runs"] = [round(v, 3) for v in entry["seconds"]]
        entry["seconds"] = median(entry["seconds"])
    return samples, poster_hash


def bench_planner():
    (OUT / "planner").mkdir(parents=True, exist_ok=True)
    request_file = OUT / "planner" / "chain_request.json"
    write(request_file, json.dumps(chain_request(), indent=1) + "\n")
    script = REPO / "Tools" / "AssetPipeline" / "planner_run.py"
    out = WORK / "planner-run"
    times, output = [], ""
    for index in range(RUNS + 1):
        seconds, output = run([sys.executable, str(script), str(request_file), "--out", str(out)], REPO)
        if index:
            times.append(seconds)
    visible = "python Tools/AssetPipeline/planner_run.py chain_request.json --out DIR\n"
    one_shot = {"seconds": median(times), "runs": [round(v, 3) for v in times],
                "ran": json.loads(output.strip().splitlines()[-1]).get("ran"), "request": size(read(request_file) + visible), "response": size(output)}
    session, schema = bench_session()
    clis, cli_poster = bench_clis()
    return {"planner_run.py (one process per call)": one_shot, "session": session, "clis": clis,
            "achieve_tool_schema": schema, "poster_identical_planner_vs_cli": sha(OUT / "planner" / POSTER) == cli_poster}


# ---------------------------------------------------------------- report
def table(header, rows):
    lines = ["| " + " | ".join(header) + " |", "|" + "|".join("---" for _ in header) + "|"]
    lines += ["| " + " | ".join(str(c) for c in row) + " |" for row in rows]
    return "\n".join(lines)


def ct(entry):
    return f'{entry["chars"]} / {entry["tokens"]}'


def markdown(r):
    a, spec, p = r["assets"], r["specs"], r["planner"]
    total = {k: {u: sum(a[x]["source"][k][u] for x in ASSETS) for u in ("chars", "tokens")}
             for k in ("sculta", "bpy_standalone", "bpy_with_lib")}
    read_once = spec["sculta spec"]  # every feature the three scripts use is listed there
    lib, signatures = spec["bpy_lib.py (whole helper file)"], spec["bpy_lib.py signatures only"]
    skill = spec["sculta SKILL.md"]

    def versus(label, sculta, bpy):
        diff = (1 - sculta / bpy) * 100
        verdict = f"Sculta {diff:.0f}% fewer" if diff > 0 else f"**Blender {(1 - bpy / sculta) * 100:.0f}% fewer**"
        return [label, sculta, bpy, verdict]

    t = "tokens"
    cumulative = [
        versus("Standalone bpy; Sculta pays core `sculta spec`", total["sculta"][t] + read_once[t], total["bpy_standalone"][t]),
        versus("Standalone bpy; Sculta pays SKILL.md", total["sculta"][t] + skill[t], total["bpy_standalone"][t]),
        versus("bpy helper lib already in repo (agent reads signatures)", total["sculta"][t] + read_once[t],
               total["bpy_with_lib"][t] + signatures[t]),
        versus("bpy helper lib written by the agent first", total["sculta"][t] + read_once[t],
               total["bpy_with_lib"][t] + lib[t]),
        versus("Scripts only (spec already in context)", total["sculta"][t], total["bpy_with_lib"][t])]
    per_asset_saving = (total["bpy_standalone"][t] - total["sculta"][t]) / len(ASSETS)

    source_rows = [[x, ct(a[x]["source"]["sculta"]), ct(a[x]["source"]["bpy_standalone"]),
                    ct(a[x]["source"]["bpy_with_lib"]), ct(a[x]["run_output"]["sculta"]),
                    ct(a[x]["run_output"]["blender"])] for x in ASSETS]
    def spread(x, key):
        runs = a[x]["seconds"][key + "_runs"]
        return f'{a[x]["seconds"][key]} ({min(runs)}-{max(runs)})'

    time_rows = [[x, spread(x, "sculta"), spread(x, "blender"), a[x]["seconds"]["blender_script_only"],
                  f'{a[x]["seconds"]["blender"] / a[x]["seconds"]["sculta"]:.0f}x'] for x in ASSETS]
    mesh_rows = []
    for x in ASSETS:
        for key in ("sculta", "blender"):
            m, e = a[x]["mesh"][key], a[x]["equivalence"]
            mesh_rows.append([x, key, m["parts"], m["tris"], f'{m["watertight_parts"]}/{m["parts"]}', sum(q["degenerate_tris"] for q in m["per_part"].values()),
                              m["glb_bytes"],
                              f'{e["max_bounds_delta_m"] * 1000:.1f} mm ({e["worst_bounds_part"]})' if key == "blender" else "",
                              ("yes" if e["within_1cm"] else "NO") if key == "blender" else ""])
    material_delta = max(a[x]["equivalence"]["max_material_delta"] for x in ASSETS)
    flags = all(a[x]["equivalence"]["material_flags_equal"] for x in ASSETS)
    volume_delta = max(a[x]["equivalence"]["max_volume_delta_pct"] for x in ASSETS)

    def prow(approach, name, e):
        return [approach, name, f'{e["seconds"]} ({min(e["runs"])}-{max(e["runs"])})', ct(e["request"]), ct(e["response"]),
                e["request"][t] + e["response"][t], ", ".join(e.get("ran") or []) or "-"]

    planner_rows = [prow("planner_run.py", "cold", p["planner_run.py (one process per call)"])]
    planner_rows += [prow("in-session achieve", n, e) for n, e in p["session"].items()]
    planner_rows += [prow("three CLIs", n, e) for n, e in p["clis"].items()]
    s, c = p["session"], p["clis"]
    verdicts = []
    for label, pn, cn in (("cold", "cold", "cold"), ("unchanged repeat", "repeat (goals only)", "repeat"),
                          ("leaf edit", "leaf edit (camera)", "leaf edit (camera)"),
                          ("geometry edit", "root edit (geometry)", "root edit (geometry)")):
        pt, ctok = (e["request"][t] + e["response"][t] for e in (s[pn], c[cn]))
        ps, cs = s[pn]["seconds"], c[cn]["seconds"]
        faster = "planner" if max(s[pn]["runs"]) < min(c[cn]["runs"]) else (
            "**CLIs**" if max(c[cn]["runs"]) < min(s[pn]["runs"]) else "inconclusive (ranges overlap)")
        verdicts.append([label, f"{ps} s vs {cs} s", faster,
                         f"{pt} vs {ctok}", "planner" if pt < ctok else "**CLIs**"])

    return f"""# Asset pipeline benchmarks (Sculta vs Blender Python; Goal Planner vs CLIs)

Generated by `ASSET_PIPELINE_RECIPES/bench/bench.py`; do not edit by hand. All numbers are **measured** on one
Windows 11 PC ({r["env"]["cpus"]} logical CPUs) unless labelled otherwise. {r["env"]["blender"]}, Sculta {r["env"]["sculta"]}.
Token column: **{TOKEN_LABEL}**. o200k_base is an OpenAI tokenizer, **not Claude's tokenizer**; treat counts as
relative sizes only. Sizes below are written `chars / tokens`.

## 1. Source and agent-visible output per asset

{table(["asset", "Sculta script", "bpy standalone", "bpy body (+ shared lib)", "Sculta stdout", "Blender stdout (unfiltered)"], source_rows)}

"bpy standalone" inlines only the helpers that asset uses. Blender's stdout can be filtered away; Sculta's
stdout includes per-part bounds and watertightness, which the bpy scripts do not print.

### What an agent has to read first

{table(["document", "chars / tokens"], [[k, ct(v)] for k, v in spec.items()])}

For bpy the assumed reading cost is **zero** (ASSUMPTION: the model already knows the API; version drift can
break that assumption, though it did not for these scripts on 5.3).

### Cumulative tokens for all {len(ASSETS)} assets (reading cost + scripts, one authoring pass)

{table(["scenario", "Sculta", "Blender", "result"], cumulative)}

Against standalone bpy the average script saving is {per_asset_saving:.0f} tokens per asset, so the core spec
({read_once[t]} tokens) is repaid after about {read_once[t] / per_asset_saving:.1f} assets if read once per context
(DERIVED from the numbers above). Retries, thinking tokens and preview images were **not** measured.

## 2. Wall time (median of {RUNS}, after one discarded warm-up; GLB export only)

{table(["asset", "Sculta CLI s (min-max)", "Blender cold process s (min-max)", "of which script+export s (inside Blender)", "cold ratio"], time_rows)}

Empty Blender start and quit: {r["blender_startup_s"]} s. A persistent Blender session would avoid most of that
start-up cost; the "inside Blender" column is the fairer comparison for that setup. The PC was shared with other
jobs during the run, so read times as rough (see the min-max spread); ratios matter more than milliseconds.

## 3. Output equivalence and mesh quality (one checker for both GLBs)

{table(["asset", "tool", "parts", "triangles", "watertight parts", "sliver tris", "GLB bytes", "max per-part bounds delta", "within 1 cm"], mesh_rows)}

Max PBR factor difference {material_delta}; material names, alpha mode and sidedness equal: {"yes" if flags else "NO"}.
Max per-part volume difference {volume_delta} % (the seat handle: Blender's bevelled poly curve narrows at the bends,
Sculta's `tube` keeps the radius better). Watertight = after welding positions (1e-5 m) every edge is used once in
each direction. "Sliver tris" collapse to a line at that tolerance (Blender boolean output). Self-intersection is
not tested; overlapping parts (e.g. backrest into seat pan) exist in both.

## 4. Where each tool was better (observed while authoring these three assets)

- Blender: all three bpy scripts ran on the first attempt. The first Sculta drafts hit two parse errors (a `def`
  macro cannot be used as a pipe op; list comprehensions iterate only `range(...)`, not a literal list).
- Blender: `bevel(all, w, segs=2)` on a box falls back in Sculta to a 1-segment chamfer (warning only). Both
  versions therefore use a chamfer; rounded upholstery would favour Blender.
- Blender: with a helper library already in the repo, it needed fewer tokens than Sculta plus its spec (section 1).
- Sculta: faster as a cold CLI, no library to maintain, strict watertight check and per-part report built in,
  no sliver triangles from its booleans on these assets.
- Not compared: UVs, textures, LODs, FBX export, visual quality, Unity import.

## 5. Goal Planner: sculta -> hullyeah -> jolteon (wheel, 256 px render)

{table(["approach", "step", "median s (min-max)", "agent request chars / tokens", "response chars / tokens", "total tokens", "engines run"], planner_rows)}

### In-session planner vs three CLIs

{table(["step", "time (planner vs CLIs)", "faster", "agent-visible tokens (planner vs CLIs)", "fewer tokens"], verdicts)}

- One-time `achieve` tool schema the agent also reads: {ct(p["achieve_tool_schema"])}. The engine specs are needed either way.
- Final PNG byte-identical between planner and CLI chain (cold): {"yes" if p["poster_identical_planner_vs_cli"] else "no"}.
- `planner_run.py` starts a new session each time, so it never benefits from the cache; it also does a plan-only pass.
- In-session timings exclude gateway start-up. Cold in-session starts engine workers, so it is a fresh-session cost.
- Request = compact JSON (planner) or script text, edit strings and command lines (CLIs). Response = tool result
  text or stdout+stderr. Planner responses contain absolute session paths, so their length depends on the folder.
- Planner receipts hold paths, hashes and sizes; the CLI output also carries geometry diagnostics (bounds,
  watertightness), so the two responses are not equal in information.
- CLI "repeat" reruns all three; an agent that knows nothing changed would simply run nothing.

## Reproduce

```
python -m venv <toolchain>/venv-bench
<toolchain>/venv-bench/Scripts/python -m pip install tiktoken
<toolchain>/venv-bench/Scripts/python ASSET_PIPELINE_RECIPES/bench/bench.py
```
Default `<toolchain>` is `D:\\TerribleTransitCo\\toolchain` (override with `TT_TOOLCHAIN`). Raw data:
`Reports/asset_pipeline/bench/results.json`.
"""


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    (OUT / "planner").mkdir(exist_ok=True)
    WORK.mkdir(parents=True, exist_ok=True)
    if "--render-only" in sys.argv:  # rebuild the markdown from the last measured results.json
        results = json.loads(read(OUT / "results.json"))
    else:
        assets, startup = bench_assets()
        results = {
            "env": {"cpus": os.cpu_count(), "python": platform.python_version(), "token_method": TOKEN_LABEL,
                    "tiktoken": getattr(ENCODING and tiktoken, "__version__", None),
                    "blender": run([wn_env.blender(), "--version"], WORK)[1].split("\n")[0].strip(),
                    "sculta": run([wn_env.binary("sculta"), "--version"], WORK)[1].strip().split()[-1]},
            "blender_startup_s": startup, "assets": assets, "specs": spec_sizes(), "planner": bench_planner()}
        write(OUT / "results.json", json.dumps(results, indent=1) + "\n")
    write(REPO / "ASSET_PIPELINE_BENCHMARKS.md", markdown(results))
    print("wrote ASSET_PIPELINE_BENCHMARKS.md")


if __name__ == "__main__":
    main()
