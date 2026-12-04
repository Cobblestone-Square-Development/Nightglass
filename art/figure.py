"""Shared steps for roles whose figure is a generated model (art/sources/): load it, fit it to the role model
rules (art/README.md), sort out its material, and give it an idle loop. Used by roles/villager*.py."""

import math

import bpy

import kit


def load(path, name):
    """Import a glTF and return it as one mesh object, transforms applied."""
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=path)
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
    figure.name = name
    for o in new:
        if o != figure and o.name in bpy.data.objects and o.type != "MESH":
            bpy.data.objects.remove(o)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    for p in figure.data.polygons:
        p.use_smooth = True
    return figure


def fit(figure, height):
    """Scale into the 0.65 x 1.4 cylinder and stand the figure on the origin, centred."""
    from mathutils import Vector
    verts = [v.co for v in figure.data.vertices]
    lo = Vector((min(v.x for v in verts), min(v.y for v in verts), min(v.z for v in verts)))
    hi = Vector((max(v.x for v in verts), max(v.y for v in verts), max(v.z for v in verts)))
    centre = Vector(((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, lo.z))
    radius = max(max(abs(v.x - centre.x), abs(v.y - centre.y)) for v in verts)
    s = min(height / (hi.z - lo.z), 0.6 / radius)
    for v in figure.data.vertices:
        v.co = (v.co - centre) * s


def _parts(figure):
    for slot in figure.material_slots:
        m = slot.material
        if m and m.node_tree:
            bsdf = next((n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
            yield m, bsdf


def material(figure, name, glow, unlit_source=False, shrink=None):
    """Lit by the table, with a little of the figure's own colour as glow so it reads at night.

    unlit_source: the source shows its colour picture as pure glow (lighting baked in); make it the base colour.
    shrink: {image name fragment: size} to scale down secondary pictures (e.g. bump and shine) for the budget.
    """
    for m, bsdf in _parts(figure):
        m.name = name
        nodes, links = m.node_tree.nodes, m.node_tree.links
        for node in nodes:
            if node.type == "TEX_IMAGE" and node.image and shrink:
                for frag, size in shrink.items():
                    if frag in node.image.name and max(node.image.size) > size:
                        node.image.scale(size, size)
        if bsdf is None:
            continue
        colour = None
        for inp in ("Base Color", "Emission Color"):
            for link in bsdf.inputs[inp].links:
                if link.from_node.type == "TEX_IMAGE":
                    colour = link.from_node
        if colour is None:
            continue
        if unlit_source:
            for link in list(bsdf.inputs["Base Color"].links) + list(bsdf.inputs["Emission Color"].links):
                links.remove(link)
            links.new(colour.outputs["Color"], bsdf.inputs["Base Color"])
            bsdf.inputs["Metallic"].default_value = 0.0
            bsdf.inputs["Roughness"].default_value = 0.85
        links.new(colour.outputs["Color"], bsdf.inputs["Emission Color"])
        bsdf.inputs["Emission Strength"].default_value = glow


def idle(figure, turn=8, lean=1.2):
    """A slow breath and a look to either side, back where it started after the 4-second loop."""
    sway = kit.pivot("Sway", (0, 0, 0))
    figure.parent = sway

    def step(obj, t):
        obj.location.z += 0.01 * (1 - math.cos(2 * math.pi * 2 * t)) / 2
        obj.rotation_euler.z += math.radians(turn) * kit.wave(t, 1)
        obj.rotation_euler.y += math.radians(lean) * kit.wave(t, 1, 0.25)

    kit.animate(sway, step)
