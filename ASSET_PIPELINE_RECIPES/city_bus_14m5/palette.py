"""Blender step: every opaque colour becomes a cell of one palette texture, so the bus draws with three materials.

blender --background --factory-startup --python palette.py -- IN.glb OUT.glb PALETTE.png REPORT.json
"""
import json
import math
import sys
from pathlib import Path

import bpy

GRID, CELL = 8, 64


def srgb(c):
    return 12.92 * c if c <= 0.0031308 else 1.055 * c ** (1 / 2.4) - 0.055


def principled(mat):
    return next(n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED")


def new_material(name, image, glow):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    tree = mat.node_tree
    shader = principled(mat)
    tex = tree.nodes.new("ShaderNodeTexImage")
    tex.image = image
    tex.interpolation = "Closest"
    tree.links.new(tex.outputs["Color"], shader.inputs["Base Color"])
    shader.inputs["Roughness"].default_value = 0.65
    shader.inputs["Metallic"].default_value = 0.0
    if glow:
        tree.links.new(tex.outputs["Color"], shader.inputs["Emission Color"])
        shader.inputs["Emission Strength"].default_value = 0.8
    return mat


def main(source, target, palette_path, report_path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=str(Path(source).resolve()))
    colours, glow, glass = {}, set(), set()
    for mat in list(bpy.data.materials):
        if not mat.use_nodes:
            continue
        shader = principled(mat)
        base = shader.inputs["Base Color"].default_value
        name = mat.name.split(".")[0]
        if name == "tt_glass":
            glass.add(mat.name)
            continue
        colours[mat.name] = tuple(srgb(base[i]) for i in range(3))
        emission = shader.inputs["Emission Color"].default_value
        if shader.inputs["Emission Strength"].default_value > 0 and max(emission[:3]) > 0.01:
            glow.add(mat.name)

    unique = sorted(set(tuple(round(v, 3) for v in c) for c in colours.values()))
    if len(unique) > GRID * GRID:
        raise RuntimeError(f"{len(unique)} colours do not fit the palette")
    image = bpy.data.images.new("tt_palette", GRID * CELL, GRID * CELL, alpha=False)
    pixels = [0.5, 0.5, 0.5, 1.0] * (GRID * CELL) ** 2
    for index, colour in enumerate(unique):
        cx, cy = index % GRID, index // GRID
        for y in range(cy * CELL, (cy + 1) * CELL):
            start = (y * GRID * CELL + cx * CELL) * 4
            pixels[start:start + CELL * 4] = [*colour, 1.0] * CELL
    image.pixels = pixels
    image.filepath_raw = str(Path(palette_path).resolve())
    image.file_format = "PNG"
    image.save()

    opaque, emissive = new_material("tt_palette", image, False), new_material("tt_palette_glow", image, True)
    cell_of = {name: unique.index(tuple(round(v, 3) for v in c)) for name, c in colours.items()}
    done = set()
    for obj in bpy.context.scene.objects:
        if obj.type != "MESH" or obj.data.name in done or obj.name.startswith("UCX_"):
            continue
        mesh = obj.data
        done.add(mesh.name)
        names = [m.name if m else "" for m in mesh.materials]
        slots, targets = [], []
        for name in names:
            wanted = None if name in glass else emissive if name in glow else opaque
            wanted = wanted or bpy.data.materials[name]
            if wanted not in slots:
                slots.append(wanted)
            targets.append(slots.index(wanted))
        while mesh.uv_layers:
            mesh.uv_layers.remove(mesh.uv_layers[0])
        uv = mesh.uv_layers.new(name="UVMap").data
        source_index = [p.material_index for p in mesh.polygons]
        for polygon, old in zip(mesh.polygons, source_index):
            index = cell_of.get(names[old], 0)
            u, v = (index % GRID + 0.5) / GRID, (index // GRID + 0.5) / GRID
            for k, loop in enumerate(polygon.loop_indices):   # a tiny polygon inside the cell, never degenerate
                angle = 2 * math.pi * k / len(polygon.loop_indices)
                uv[loop].uv = (u + 0.2 / GRID * math.cos(angle), v + 0.2 / GRID * math.sin(angle))
        mesh.materials.clear()
        for mat in slots:
            mesh.materials.append(mat)
        for polygon, old in zip(mesh.polygons, source_index):
            polygon.material_index = targets[old]

    bpy.ops.export_scene.gltf(filepath=str(Path(target).resolve()), export_format="GLB", export_extras=False)
    Path(report_path).write_text(json.dumps({"colours": len(unique), "source_materials": len(colours) + len(glass),
                                             "result_materials": ["tt_palette", "tt_palette_glow", "tt_glass"]}, indent=1) + "\n", encoding="utf-8")


main(*sys.argv[sys.argv.index("--") + 1:])
