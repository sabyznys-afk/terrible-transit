"""Surface families of the Toybox material system (Documentation/TOYBOX_MATERIALS.md).

Every opaque vertex carries its family in a second UV layer: UVMap stays the palette cell, "Surface".x is the family
number.  Unity imports that as TEXCOORD1 and the TerribleTransit/Toybox shader reads it, so one material draws paint,
rubber, brick and asphalt differently and no asset needs more material slots.  The numbers are a contract with
Game/Assets/Art/WN/Shaders/ToyboxCommon.hlsl: append only, never renumber.
"""
FAMILY = {
    "matte": 0,           # painted toy wood or card: the default
    "paint_vehicle": 1,   # glossy painted vehicle metal
    "paint_arch": 2,      # satin painted plaster and render
    "plastic": 3,         # soft moulded plastic
    "rubber": 4,          # tyres, seals
    "metal": 5,           # chrome and bare metal trim
    "fabric": 6,          # upholstery, clothing, awning cloth
    "wood": 7,            # grain
    "brick": 8,           # courses and mortar are drawn by the shader
    "stone": 9,           # ashlar blocks
    "concrete": 10,       # pavement, kerbs; puddles when wet
    "asphalt": 11,        # road; puddles when wet
    "vegetation": 12,     # leaves and grass
    "skin": 13,           # characters
    "hair": 14,           # characters
    "lamp": 15,           # emissive surfaces on a glow material
}
LAYER = "Surface"


def set_family(mesh, face_family):
    """face_family: one family name per polygon, in mesh.polygons order.  Adds or refills the Surface layer."""
    layer = mesh.uv_layers.get(LAYER) or mesh.uv_layers.new(name=LAYER, do_init=False)
    for poly, name in zip(mesh.polygons, face_family):
        for loop in poly.loop_indices:
            layer.data[loop].uv = (float(FAMILY[name]), 0.0)
    mesh.uv_layers.active_index = 0


def soften(obj):
    """Rounded-looking chamfers at no triangle cost: smooth shading with face-area weighted normals.

    Edges sharper than 55 degrees stay sharp.  The modifier is applied, so exports carry plain normals.
    """
    import math

    import bpy

    mesh = obj.data
    for poly in mesh.polygons:
        poly.use_smooth = True
    mesh.set_sharp_from_angle(angle=math.radians(55))
    modifier = obj.modifiers.new("tt_normals", "WEIGHTED_NORMAL")
    modifier.mode, modifier.weight, modifier.keep_sharp = "FACE_AREA", 100, True
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.modifier_apply(modifier=modifier.name)
