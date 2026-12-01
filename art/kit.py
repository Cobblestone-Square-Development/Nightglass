"""Shared building blocks for the role models: scene reset, materials, primitives, the common plinth,
looping animation, glTF export and preview renders. Runs inside Blender (bpy)."""

import math

import bpy

# Frames per loop. Every role's idle animation lasts LOOP frames at FPS and its last frame equals its first,
# so it repeats seamlessly in the game.
FPS = 24
LOOP = 96

# Team colours, from src/Nightglass.Web/wwwroot/css/app.css.
VILLAGE = "#e8a94f"
WOLVES = "#d9475a"
SOLO = "#a678e8"
INK = "#0b0d17"
MOON = "#f3ecd6"


def rgb(hex_colour, alpha=1.0):
    """sRGB hex to the linear RGBA Blender's material inputs expect."""
    h = hex_colour.lstrip("#")

    def lin(c):
        c = int(c, 16) / 255
        return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4

    return (lin(h[0:2]), lin(h[2:4]), lin(h[4:6]), alpha)


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    # One glTF animation per file, named after the scene (export_animation_mode="SCENE").
    scene.name = "Idle"
    scene.render.fps = FPS
    scene.frame_start = 0
    scene.frame_end = LOOP
    return scene


_materials = {}


def mat(name, colour, rough=0.65, metal=0.0, emit=None, strength=0.0, alpha=1.0):
    """A Principled material. The game may re-tint the one named "Team", so keep it the team colour."""
    m = bpy.data.materials.get(name)
    if m is None:
        m = bpy.data.materials.new(name)
        m.use_nodes = True
    bsdf = m.node_tree.nodes["Principled BSDF"]
    bsdf.inputs["Base Color"].default_value = rgb(colour)
    bsdf.inputs["Roughness"].default_value = rough
    bsdf.inputs["Metallic"].default_value = metal
    if emit is not None:
        bsdf.inputs["Emission Color"].default_value = rgb(emit)
        bsdf.inputs["Emission Strength"].default_value = strength
    if alpha < 1.0:
        bsdf.inputs["Alpha"].default_value = alpha
        m.surface_render_method = "BLENDED"
    return m


def _finish(obj, name, material, parent, bevel):
    obj.name = name
    if material is not None:
        obj.data.materials.append(material)
    if parent is not None:
        obj.parent = parent
    if bevel:
        mod = obj.modifiers.new("Bevel", "BEVEL")
        mod.width = bevel
        mod.segments = 1
        mod.limit_method = "ANGLE"
    return obj


def box(name, size, loc, material, rot=(0, 0, 0), parent=None, bevel=0.0):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc, rotation=rot)
    obj = bpy.context.active_object
    obj.scale = size
    return _finish(obj, name, material, parent, bevel)


def cyl(name, radius, depth, loc, material, verts=12, rot=(0, 0, 0), parent=None, bevel=0.0):
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=radius, depth=depth, location=loc, rotation=rot)
    return _finish(bpy.context.active_object, name, material, parent, bevel)


def cone(name, r1, r2, depth, loc, material, verts=8, rot=(0, 0, 0), parent=None, bevel=0.0):
    bpy.ops.mesh.primitive_cone_add(vertices=verts, radius1=r1, radius2=r2, depth=depth, location=loc, rotation=rot)
    return _finish(bpy.context.active_object, name, material, parent, bevel)


def ico(name, radius, loc, material, subdiv=1, scale=(1, 1, 1), rot=(0, 0, 0), parent=None):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=subdiv, radius=radius, location=loc, rotation=rot)
    obj = bpy.context.active_object
    obj.scale = scale
    return _finish(obj, name, material, parent, 0.0)


def torus(name, major, minor, loc, material, rot=(0, 0, 0), segs=24, ring=6, parent=None):
    bpy.ops.mesh.primitive_torus_add(major_radius=major, minor_radius=minor, major_segments=segs,
                                     minor_segments=ring, location=loc, rotation=rot)
    return _finish(bpy.context.active_object, name, material, parent, 0.0)


def pivot(name, loc=(0, 0, 0), parent=None):
    """An empty to group and animate parts around a point."""
    obj = bpy.data.objects.new(name, None)
    obj.location = loc
    bpy.context.scene.collection.objects.link(obj)
    if parent is not None:
        obj.parent = parent
    return obj


def cut(target, cutter):
    """Subtract cutter from target (applied on export), and hide the cutter from everything."""
    mod = target.modifiers.new("Cut", "BOOLEAN")
    mod.operation = "DIFFERENCE"
    mod.object = cutter
    cutter.hide_render = True
    cutter.hide_viewport = True
    cutter["cutter"] = True
    return target


def plinth(team_colour):
    """The round stone base every role stands on, with a ring in the team colour. Top surface at z=0."""
    stone = mat("Stone", "#2a2d3c", rough=0.85)
    team = mat("Team", team_colour, rough=0.4, emit=team_colour, strength=1.2)
    cyl("Plinth", 0.62, 0.12, (0, 0, -0.06), stone, verts=16, bevel=0.02)
    torus("TeamRing", 0.62, 0.022, (0, 0, -0.02), team, segs=32, ring=6)
    return team


def crescent(name, radius, depth, loc, material, bite, offset, verts=32, parent=None, cut_depth=None):
    """A crescent moon facing the camera: a disc of `radius` with a disc of radius `bite` cut out of it, its centre
    moved by `offset` (x, z) from the disc's. The cutter is `cut_depth` thick (default: 4x the disc)."""
    face_camera = (math.radians(90), 0, 0)
    disc = cyl(name, radius, depth, loc, material, verts=verts, rot=face_camera, parent=parent)
    x, y, z = loc
    hole = cyl(f"{name}Cut", bite, cut_depth or depth * 4, (x + offset[0], y, z + offset[1]), None, verts=verts, rot=face_camera,
               parent=parent)
    return cut(disc, hole)


def animate(obj, fn, step=2):
    """Key obj's location, rotation and scale from fn(obj, t) for t in [0, 1], every `step` frames.
    fn must give the same pose at t=0 and t=1 so the loop is seamless."""
    prefs = bpy.context.preferences.edit
    old = prefs.keyframe_new_interpolation_type
    prefs.keyframe_new_interpolation_type = "LINEAR"
    base = (obj.location.copy(), obj.rotation_euler.copy(), obj.scale.copy())
    try:
        for frame in range(0, LOOP + 1, step):
            obj.location, obj.rotation_euler, obj.scale = (v.copy() for v in base)
            fn(obj, frame / LOOP)
            for path in ("location", "rotation_euler", "scale"):
                obj.keyframe_insert(path, frame=frame)
    finally:
        prefs.keyframe_new_interpolation_type = old
        bpy.context.scene.frame_set(0)


def wave(t, cycles=1, phase=0.0):
    """sin over the loop: whole cycles only, so it loops."""
    return math.sin(2 * math.pi * (cycles * t + phase))


def ease(t):
    """0 -> 1 -> 0 over the loop, easing in and out."""
    return 0.5 - 0.5 * math.cos(2 * math.pi * t)


def turn(t, turns=1):
    """An angle for `turns` whole turns over the loop (negative turns go the other way)."""
    return turns * 2 * math.pi * t


def export(path):
    bpy.ops.object.select_all(action="DESELECT")
    for obj in bpy.context.scene.objects:
        obj.select_set(obj.type in {"MESH", "EMPTY"} and not obj.get("cutter"))
    bpy.ops.export_scene.gltf(
        filepath=path,
        export_format="GLB",
        use_selection=True,
        export_apply=True,
        export_animation_mode="SCENE",
        export_cameras=False,
        export_lights=False,
    )


def _look_at(obj, target):
    from mathutils import Vector
    direction = Vector(target) - obj.location
    obj.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()


def stage(team_colour):
    """Camera and lights for preview renders only (not exported)."""
    scene = bpy.context.scene
    world = bpy.data.worlds.new("Night")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs["Color"].default_value = rgb(INK)
    scene.world = world

    cam = bpy.data.cameras.new("Cam")
    cam.lens = 60
    cam_obj = bpy.data.objects.new("Cam", cam)
    scene.collection.objects.link(cam_obj)
    cam_obj.location = (1.9, -3.6, 1.7)
    _look_at(cam_obj, (0, 0, 0.55))
    scene.camera = cam_obj

    def light(name, kind, loc, colour, energy, size=1.0):
        data = bpy.data.lights.new(name, kind)
        data.energy = energy
        data.color = rgb(colour)[:3]
        if kind == "AREA":
            data.size = size
        obj = bpy.data.objects.new(name, data)
        obj.location = loc
        scene.collection.objects.link(obj)
        _look_at(obj, (0, 0, 0.5))

    light("Key", "AREA", (2.5, -2.5, 3.0), "#ffe2b8", 260, 2.0)
    light("Fill", "AREA", (-3.0, -1.5, 1.5), "#8a9cff", 70, 3.0)
    light("Rim", "AREA", (0.0, 3.0, 2.0), team_colour, 220, 2.0)

    scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x = 480
    scene.render.resolution_y = 480
    scene.render.film_transparent = False


def render(path, frame):
    scene = bpy.context.scene
    scene.frame_set(frame)
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    scene.frame_set(0)
