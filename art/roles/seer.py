"""Seer: the witch from the character sheet, standing on the plinth, swaying gently as she looks into the night.

Her figure is a generated model (art/sources/witch.glb, see art/sources/README.md). This script fits it to the
role model rules (art/README.md): scaled into the 0.65 x 1.4 cylinder and standing on the plinth, keeping
the source's full detail, with a 4-second idle loop.
"""

import math
import os

import bpy

import kit

TEAM = kit.VILLAGE

SOURCE = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "sources", "witch.glb")
HEIGHT = 1.38         # standing height above the plinth top
TRIANGLES = None      # keep all 12,000 of the source's triangles (a number cuts it down)
TEXTURE = None        # keep the source's 2048 px colour, bump and shine pictures (a number shrinks them)


def _import_figure():
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=SOURCE)
    new = [o for o in bpy.data.objects if o not in before]
    meshes = [o for o in new if o.type == "MESH"]

    bpy.ops.object.select_all(action="DESELECT")
    for o in meshes:
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
    if len(meshes) > 1:
        bpy.ops.object.join()
    figure = bpy.context.view_layer.objects.active
    figure.name = "Witch"
    for o in new:
        if o != figure and o.name in bpy.data.objects and o.type != "MESH":
            bpy.data.objects.remove(o)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    return figure


def _fit(figure):
    """Scale into the cylinder and stand the figure on the origin, centred."""
    from mathutils import Vector
    verts = [figure.matrix_world @ v.co for v in figure.data.vertices]
    lo = Vector((min(v.x for v in verts), min(v.y for v in verts), min(v.z for v in verts)))
    hi = Vector((max(v.x for v in verts), max(v.y for v in verts), max(v.z for v in verts)))
    centre = Vector(((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, lo.z))
    radius = max(max(abs(v.x - centre.x), abs(v.y - centre.y)) for v in verts)
    s = min(HEIGHT / (hi.z - lo.z), 0.6 / radius)
    for v in figure.data.vertices:
        v.co = (v.co - centre) * s


def _reduce(figure):
    tris = sum(len(p.vertices) - 2 for p in figure.data.polygons)
    if TRIANGLES and tris > TRIANGLES:
        m = figure.modifiers.new("Reduce", "DECIMATE")
        m.ratio = TRIANGLES / tris
        bpy.context.view_layer.objects.active = figure
        bpy.ops.object.modifier_apply(modifier=m.name)
    # The generator's surface is smooth; keep it smooth after cutting.
    for p in figure.data.polygons:
        p.use_smooth = True


def _textures(figure):
    for slot in figure.material_slots:
        m = slot.material
        if not m or not m.node_tree:
            continue
        m.name = "Witch"
        for node in m.node_tree.nodes:
            if node.type == "TEX_IMAGE" and node.image:
                img = node.image
                if TEXTURE and max(img.size) > TEXTURE:
                    img.scale(TEXTURE, TEXTURE)
        bsdf = m.node_tree.nodes.get("Principled BSDF")
        if bsdf:
            # Her palette is deep purple; a little of her own colour as glow keeps her readable at night.
            base = bsdf.inputs["Base Color"]
            tex = base.links[0].from_node if base.is_linked else None
            if tex is not None and tex.type == "TEX_IMAGE":
                m.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Emission Color"])
                bsdf.inputs["Emission Strength"].default_value = 0.35


def build():
    team = kit.plinth(TEAM)
    figure = _import_figure()
    _fit(figure)
    _reduce(figure)
    _textures(figure)

    sway = kit.pivot("Sway", (0, 0, 0))
    figure.parent = sway

    def idle(obj, t):
        # A slow breath and a glance to either side, back where she started after one loop.
        obj.location.z += 0.012 * (1 - math.cos(2 * math.pi * 2 * t)) / 2
        obj.rotation_euler.z += math.radians(10) * kit.wave(t, 1)
        obj.rotation_euler.x += math.radians(1.5) * kit.wave(t, 2, 0.25)

    kit.animate(sway, idle)
    return team
