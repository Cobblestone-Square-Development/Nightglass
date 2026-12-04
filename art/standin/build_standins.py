"""Nightglass character kit: one shared base body + rig, swappable outfits.
Run:  python3 build_characters.py   (uses the bpy module; also works inside Blender's Text Editor)
Exports: out/<role>.glb and out/nightglass_characters.blend
Conventions: Z up, character faces -Y (Blender front view). glTF export turns that into +Y up, facing +Z.
"""
import bpy, bmesh, math, os, random
from mathutils import Vector, Matrix

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'out')  # art/standin/out
os.makedirs(OUT, exist_ok=True)

# ---------------------------------------------------------------- helpers
def hexcol(h):
    h = h.lstrip('#')
    c = [int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return [((x + 0.055) / 1.055) ** 2.4 if x > 0.04045 else x / 12.92 for x in c] + [1.0]

MATS = {}
def mat(name, color, rough=0.85, metal=0.0):
    key = (name, color)
    if key in MATS:
        return MATS[key]
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes.get('Principled BSDF')
    b.inputs['Base Color'].default_value = hexcol(color)
    b.inputs['Roughness'].default_value = rough
    b.inputs['Metallic'].default_value = metal
    MATS[key] = m
    return m

def link(ob, coll):
    coll.objects.link(ob)
    return ob

def flat(ob):
    for p in ob.data.polygons:
        p.use_smooth = False

def smooth(ob):
    for p in ob.data.polygons:
        p.use_smooth = True

def apply_mods(ob):
    bpy.context.view_layer.objects.active = ob
    for o in bpy.context.selected_objects:
        o.select_set(False)
    ob.select_set(True)
    for m in list(ob.modifiers):
        bpy.ops.object.modifier_apply(modifier=m.name)

def new_obj(name, coll, bm_fn):
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    bm_fn(bm)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    coll.objects.link(ob)
    return ob

def sphere(bm, r=1.0, seg=12, rings=8):
    bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=rings, radius=r)

def cube(bm, size=1.0):
    bmesh.ops.create_cube(bm, size=size)

def xform(ob, loc=(0, 0, 0), scale=(1, 1, 1), rot=(0, 0, 0)):
    ob.location = loc
    ob.scale = scale
    ob.rotation_euler = [math.radians(a) for a in rot]
    bpy.context.view_layer.update()
    bpy.context.view_layer.objects.active = ob
    for o in bpy.context.selected_objects:
        o.select_set(False)
    ob.select_set(True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    return ob

def bevel(ob, w=0.01, seg=1):
    m = ob.modifiers.new('bev', 'BEVEL')
    m.width = w
    m.segments = seg
    m.limit_method = 'ANGLE'
    apply_mods(ob)

def jitter(ob, amt=0.004, seed=1):
    """Small random vertex offsets: breaks perfect symmetry so it reads as hand-made."""
    rnd = random.Random(seed)
    for v in ob.data.vertices:
        v.co += Vector((rnd.uniform(-amt, amt), rnd.uniform(-amt, amt), rnd.uniform(-amt, amt)))

def setmat(ob, m):
    ob.data.materials.clear()
    ob.data.materials.append(m)

# ---------------------------------------------------------------- the rig
BONES = [
    # name, head, tail, parent
    ('hips', (0, 0, 0.95), (0, 0, 1.10), None),
    ('spine', (0, 0, 1.10), (0, 0, 1.30), 'hips'),
    ('chest', (0, 0, 1.30), (0, 0, 1.47), 'spine'),
    ('neck', (0, 0.005, 1.47), (0, 0.005, 1.58), 'chest'),
    ('head', (0, 0.005, 1.58), (0, 0.005, 1.86), 'neck'),
]
for s, x in (('L', 1), ('R', -1)):
    BONES += [
        (f'shoulder.{s}', (0.05 * x, 0, 1.44), (0.19 * x, 0.01, 1.42), 'chest'),
        (f'upper_arm.{s}', (0.19 * x, 0.01, 1.42), (0.245 * x, 0.03, 1.15), f'shoulder.{s}'),
        (f'forearm.{s}', (0.245 * x, 0.03, 1.15), (0.275 * x, 0.0, 0.91), f'upper_arm.{s}'),
        (f'hand.{s}', (0.275 * x, 0.0, 0.91), (0.285 * x, -0.005, 0.80), f'forearm.{s}'),
        (f'thigh.{s}', (0.095 * x, 0, 0.93), (0.105 * x, -0.005, 0.52), 'hips'),
        (f'shin.{s}', (0.105 * x, -0.005, 0.52), (0.11 * x, 0.02, 0.10), f'thigh.{s}'),
        (f'foot.{s}', (0.11 * x, 0.02, 0.10), (0.11 * x, -0.11, 0.03), f'shin.{s}'),
    ]

def make_rig(name, coll):
    arm = bpy.data.armatures.new(name)
    ob = bpy.data.objects.new(name, arm)
    coll.objects.link(ob)
    bpy.context.view_layer.objects.active = ob
    for o in bpy.context.selected_objects:
        o.select_set(False)
    ob.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT')
    eb = arm.edit_bones
    for n, h, t, p in BONES:
        b = eb.new(n)
        b.head, b.tail = h, t
        if p:
            b.parent = eb[p]
            b.use_connect = False
    bpy.ops.object.mode_set(mode='OBJECT')
    return ob

# ---------------------------------------------------------------- base body
def make_body(name, coll, build=1.0, outfit=None):
    """Skin-modifier skeleton -> subdivided, flat-shaded body. build >1 = stockier."""
    b = build * 1.22
    pts = [
        ((0, 0, 0.97), (0.165 * b, 0.115 * b)),   # 0 pelvis
        ((0, 0, 1.12), (0.150 * b, (0.110 + 0.03 * (build - 1) * 7) * b)),   # 1 waist (belly when stocky)
        ((0, -0.005, 1.30), (0.180 * b, 0.122 * b)),  # 2 chest
        ((0, 0, 1.42), (0.170 * b, 0.110 * b)),   # 3 upper chest
        ((0, 0.005, 1.52), (0.068, 0.066)),       # 4 neck
        ((0, 0.005, 1.61), (0.062, 0.060)),       # 5 neck top
    ]
    edges = [(0, 1), (1, 2), (2, 3), (3, 4), (4, 5)]
    for x in (1, -1):
        i = len(pts)
        pts += [
            ((0.095 * x, 0, 0.92), (0.09 * b, 0.095 * b)),    # hip
            ((0.105 * x, -0.005, 0.52), (0.068 * b, 0.07 * b)),  # knee
            ((0.11 * x, 0.02, 0.13), (0.056, 0.058)),          # ankle
            ((0.19 * x, 0.01, 1.42), (0.062 * b, 0.062 * b)),  # shoulder
            ((0.245 * x, 0.03, 1.15), (0.050 * b, 0.052 * b)),  # elbow
            ((0.275 * x, 0.0, 0.92), (0.046, 0.042)),          # wrist
        ]
        edges += [(0, i), (i, i + 1), (i + 1, i + 2), (3, i + 3), (i + 3, i + 4), (i + 4, i + 5)]
    me = bpy.data.meshes.new(name)
    me.from_pydata([p for p, _ in pts], edges, [])
    ob = bpy.data.objects.new(name, me)
    coll.objects.link(ob)
    sk = ob.modifiers.new('skin', 'SKIN')
    sk.branch_smoothing = 0.6
    for i, (_, r) in enumerate(pts):
        d = me.skin_vertices[0].data[i]
        d.radius = r
        d.use_root = (i == 0)
    sub = ob.modifiers.new('sub', 'SUBSURF')
    sub.levels = 1
    apply_mods(ob)
    jitter(ob, 0.003, seed=len(name))
    flat(ob)
    # outfit regions -> material slots
    o = outfit
    ob.data.materials.append(o['shirt'])
    ob.data.materials.append(o['pants'])
    ob.data.materials.append(o.get('neck', o['skin']))
    for p in ob.data.polygons:
        c = p.center
        if c.z > 1.49 and abs(c.x) < 0.09:
            p.material_index = 2
        elif c.z < 1.0 and abs(c.x) < 0.2:
            p.material_index = 1
        else:
            p.material_index = 0
    return ob

# ---------------------------------------------------------------- head
def make_head(name, coll, o, look='calm', round_=1.0):
    """Head built around the head bone base (0, 0.005, 1.58)."""
    parts = []
    base = Vector((0, 0.005, 1.58))
    skin = o['skin']

    def skull(bm):
        sphere(bm, 0.12, 14, 10)
        for v in bm.verts:
            v.co.x *= 0.9 * round_
            v.co.y *= 0.98
            v.co.z *= 1.08
            if v.co.z < -0.02:   # jaw taper + chin forward
                t = min(1, (-0.02 - v.co.z) / 0.1)
                v.co.x *= 1 - 0.22 * t / round_
                v.co.y -= 0.012 * t if v.co.y < 0 else 0
            if v.co.y < -0.06 and 0.0 < v.co.z < 0.06:  # cheekbones / brow plane
                v.co.y -= 0.004
    h = new_obj(name + '_head', coll, skull)
    xform(h, loc=base + Vector((0, 0, 0.13)))
    jitter(h, 0.002, 3)
    setmat(h, skin)
    flat(h)
    parts.append(h)

    def nose(bm):
        bmesh.ops.create_cone(bm, cap_ends=True, segments=4, radius1=0.022, radius2=0.004, depth=0.05)
    n = new_obj(name + '_nose', coll, nose)
    xform(n, loc=base + Vector((0, -0.118, 0.115)), rot=(-70, 0, 45), scale=(1, 0.8, 1))
    setmat(n, skin); flat(n); parts.append(n)

    for x in (1, -1):
        def ear(bm):
            sphere(bm, 1.0, 8, 6)
        e = new_obj(name + '_ear', coll, ear)
        xform(e, loc=base + Vector((0.106 * x * round_, 0.0, 0.12)), scale=(0.018, 0.03, 0.04))
        setmat(e, skin); flat(e); parts.append(e)

        def ew(bm):
            sphere(bm, 1.0, 10, 6)
        w = new_obj(name + '_eyew', coll, ew)
        xform(w, loc=base + Vector((0.042 * x, -0.1, 0.135)), scale=(0.02, 0.008, 0.012))
        setmat(w, mat('eye_white', '#efe8dc', 0.4)); flat(w); parts.append(w)
        p = new_obj(name + '_pupil', coll, ew)
        xform(p, loc=base + Vector((0.042 * x, -0.106, 0.135)), scale=(0.0105, 0.005, 0.0105))
        setmat(p, mat('pupil', '#2a1d16', 0.3)); flat(p); parts.append(p)

        def brow(bm):
            cube(bm, 1.0)
        br = new_obj(name + '_brow', coll, brow)
        tilt = {'angry': -18, 'calm': 4, 'worried': 14}[look]
        xform(br, loc=base + Vector((0.045 * x, -0.106, 0.163)), scale=(0.05, 0.012, 0.011), rot=(0, tilt * x, 0))
        setmat(br, o['hair']); flat(br); parts.append(br)

    def mouth(bm):
        cube(bm, 1.0)
    mo = new_obj(name + '_mouth', coll, mouth)
    xform(mo, loc=base + Vector((0, -0.11, 0.062)), scale=(0.04, 0.006, 0.007))
    setmat(mo, mat('mouth', '#7a3b30', 0.6)); flat(mo); parts.append(mo)

    # hair: back-of-head shell
    def hair(bm):
        sphere(bm, 0.128, 14, 10)
        kill = [v for v in bm.verts if v.co.y < -0.02 and v.co.z < 0.07 or v.co.z < -0.06]
        bmesh.ops.delete(bm, geom=kill, context='VERTS')
        for v in bm.verts:
            v.co.x *= 0.92 * round_
            v.co.z *= 1.08
    hr = new_obj(name + '_hair', coll, hair)
    xform(hr, loc=base + Vector((0, 0.004, 0.135)))
    jitter(hr, 0.005, 9)
    m = hr.modifiers.new('sol', 'SOLIDIFY'); m.thickness = 0.008
    apply_mods(hr)
    setmat(hr, o['hair']); flat(hr); parts.append(hr)
    return parts

def make_hands(name, coll, m):
    parts = []
    for x, s in ((1, 'L'), (-1, 'R')):
        def palm(bm):
            cube(bm, 1.0)
        p = new_obj(f'{name}_hand.{s}', coll, palm)
        xform(p, loc=(0.286 * x, -0.004, 0.855), scale=(0.07, 0.11, 0.14), rot=(0, 6 * x, 0))
        bevel(p, 0.012, 1)
        jitter(p, 0.002, 4)
        def th(bm):
            cube(bm, 1.0)
        t = new_obj(f'{name}_thumb.{s}', coll, th)
        xform(t, loc=(0.268 * x, -0.055, 0.885), scale=(0.032, 0.032, 0.075), rot=(25, -20 * x, 0))
        bevel(t, 0.008, 1)
        for o in (p, t):
            setmat(o, m); flat(o)
        parts.append((p, f'hand.{s}'))
        parts.append((t, f'hand.{s}'))
    return parts

def make_boots(name, coll, m, chunky=1.0):
    parts = []
    for x, s in ((1, 'L'), (-1, 'R')):
        def boot(bm):
            cube(bm, 1.0)
            for v in bm.verts:
                if v.co.y < 0 and v.co.z > 0:
                    v.co.z -= 0.25   # sloped toe
        b = new_obj(f'{name}_boot.{s}', coll, boot)
        xform(b, loc=(0.11 * x, -0.035, 0.055), scale=(0.105 * chunky, 0.25, 0.11))
        bevel(b, 0.014, 1)
        def shaft(bm):
            bmesh.ops.create_cone(bm, cap_ends=True, segments=8, radius1=0.062 * chunky, radius2=0.066 * chunky, depth=0.2)
        sh = new_obj(f'{name}_shaft.{s}', coll, shaft)
        xform(sh, loc=(0.11 * x, 0.02, 0.2))
        jitter(b, 0.003, 7); jitter(sh, 0.003, 8)
        for o in (b, sh):
            setmat(o, m); flat(o)
        parts.append((b, f'foot.{s}'))
        parts.append((sh, f'shin.{s}'))
    return parts

# ---------------------------------------------------------------- outfits
def flat_cap(name, coll, m):
    base = Vector((0, 0.005, 1.58))
    def crown(bm):
        sphere(bm, 0.137, 14, 8)
        kill = [v for v in bm.verts if v.co.z < -0.005]
        bmesh.ops.delete(bm, geom=kill, context='VERTS')
        for v in bm.verts:
            v.co.z *= 0.55
            if v.co.y < 0:
                v.co.z -= 0.012 * (-v.co.y / 0.137)   # tilts forward
            v.co.y *= 1.08
    c = new_obj(name + '_cap', coll, crown)
    xform(c, loc=base + Vector((0, 0.005, 0.2)))
    m2 = c.modifiers.new('sol', 'SOLIDIFY'); m2.thickness = 0.012
    apply_mods(c)
    def peak(bm):
        bmesh.ops.create_cone(bm, cap_ends=True, segments=10, radius1=0.1, radius2=0.1, depth=0.012)
        kill = [v for v in bm.verts if v.co.y > -0.01]
        bmesh.ops.delete(bm, geom=kill, context='VERTS')
    pk = new_obj(name + '_peak', coll, peak)
    xform(pk, loc=base + Vector((0, -0.1, 0.19)), rot=(-12, 0, 0), scale=(1.15, 0.75, 1))
    jitter(c, 0.003, 11)
    out = []
    for o in (c, pk):
        setmat(o, m); flat(o); out.append((o, 'head'))
    return out

def beanie(name, coll, m):
    base = Vector((0, 0.005, 1.58))
    def dome(bm):
        sphere(bm, 0.133, 14, 10)
        kill = [v for v in bm.verts if v.co.z < -0.035]
        bmesh.ops.delete(bm, geom=kill, context='VERTS')
        for v in bm.verts:
            v.co.x *= 0.95
            v.co.z *= 1.02
    d = new_obj(name + '_beanie', coll, dome)
    xform(d, loc=base + Vector((0, 0.004, 0.19)))
    sol = d.modifiers.new('sol', 'SOLIDIFY'); sol.thickness = 0.01
    apply_mods(d)
    def cuff(bm):
        bmesh.ops.create_cone(bm, cap_ends=False, segments=14, radius1=0.131, radius2=0.128, depth=0.05)
    cf = new_obj(name + '_cuff', coll, cuff)
    xform(cf, loc=base + Vector((0, 0.004, 0.182)), scale=(0.95, 1.0, 1))
    sol = cf.modifiers.new('sol', 'SOLIDIFY'); sol.thickness = 0.014
    apply_mods(cf)
    jitter(d, 0.004, 21)
    out = []
    for o in (d, cf):
        setmat(o, m); flat(o); out.append((o, 'head'))
    return out

def face_mask(name, coll, m):
    base = Vector((0, 0.005, 1.58))
    def shell(bm):
        sphere(bm, 0.129, 16, 12)
        kill = [v for v in bm.verts if v.co.z > -0.012 or v.co.y > -0.035 or v.co.z < -0.15]
        bmesh.ops.delete(bm, geom=kill, context='VERTS')
        for v in bm.verts:
            v.co.x *= 0.92
            v.co.z *= 1.08
            if v.co.y < -0.05 and v.co.z < -0.08:   # drapes down off the chin
                v.co.z -= 0.04 * (-0.08 - v.co.z) / 0.07 + 0.015
    sh = new_obj(name + '_mask', coll, shell)
    xform(sh, loc=base + Vector((0, -0.002, 0.118)))
    sol = sh.modifiers.new('sol', 'SOLIDIFY'); sol.thickness = 0.008
    apply_mods(sh)
    jitter(sh, 0.003, 31)
    setmat(sh, m); flat(sh)
    return [(sh, 'head')]

def hood_down(name, coll, m):
    def blob(bm):
        sphere(bm, 1.0, 12, 8)
    h = new_obj(name + '_hood', coll, blob)
    xform(h, loc=(0, 0.125, 1.5), scale=(0.17, 0.09, 0.085), rot=(-15, 0, 0))
    jitter(h, 0.006, 41)
    setmat(h, m); flat(h)
    return [(h, 'chest')]

def satchel(name, coll, leather, strap_m):
    out = []
    def box(bm):
        cube(bm, 1.0)
    bag = new_obj(name + '_bag', coll, box)
    xform(bag, loc=(-0.25, -0.08, 0.96), scale=(0.18, 0.075, 0.14), rot=(0, 0, 18))
    bevel(bag, 0.012, 1)
    flap = new_obj(name + '_flap', coll, box)
    xform(flap, loc=(-0.256, -0.122, 0.985), scale=(0.18, 0.012, 0.095), rot=(-4, 0, 18))
    bevel(flap, 0.004, 1)
    for o in (bag, flap):
        setmat(o, leather); flat(o); out.append((o, 'hips'))
    # strap: left shoulder -> right hip, front and back
    for y, rx in ((-0.158, 6), (0.152, -6)):
        st = new_obj(name + '_strap', coll, box)
        xform(st, loc=(-0.04, y, 1.21), scale=(0.042, 0.014, 0.66), rot=(rx, -34 if y < 0 else 34, 0))
        setmat(st, strap_m); flat(st); out.append((st, 'spine'))
    return out

def vest(name, coll, body, m):
    """Open vest: a shell copied from the body's torso faces."""
    me = body.data
    bm = bmesh.new()
    bm.from_mesh(me)
    keep = set()
    for f in bm.faces:
        c = f.calc_center_median()
        armish = abs(c.x) > 0.2 and c.z < 1.4
        if 1.0 < c.z < 1.46 and not armish and abs(c.x) < 0.25:
            if not (c.y < 0 and abs(c.x) < 0.055):  # open front
                keep.add(f)
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f not in keep], context='FACES')
    for v in bm.verts:
        v.co += v.normal * 0.012
    v_me = bpy.data.meshes.new(name + '_vest')
    bm.to_mesh(v_me)
    bm.free()
    ob = bpy.data.objects.new(name + '_vest', v_me)
    coll.objects.link(ob)
    sol = ob.modifiers.new('sol', 'SOLIDIFY'); sol.thickness = 0.012
    apply_mods(ob)
    setmat(ob, m); flat(ob)
    return [(ob, None)]   # None = skinned to the rig

def apron(name, coll, m, strap_m, brass):
    out = []
    def panel(bm):
        bmesh.ops.create_grid(bm, x_segments=4, y_segments=6, size=0.5)
    sk = new_obj(name + '_apron', coll, panel)
    xform(sk, loc=(0, -0.175, 0.86), rot=(90, 0, 0), scale=(0.44, 0.6, 1.0))
    for v in sk.data.vertices:   # wrap around the belly
        v.co.y += 1.2 * (v.co.x ** 2) - (0.03 if v.co.z > 1.0 else 0.0)
    bib = new_obj(name + '_bib', coll, panel)
    xform(bib, loc=(0, -0.168, 1.27), rot=(90, 0, 0), scale=(0.27, 0.3, 1.0))
    for v in bib.data.vertices:
        v.co.y += 1.0 * (v.co.x ** 2)
    for o in (sk, bib):
        sol = o.modifiers.new('sol', 'SOLIDIFY'); sol.thickness = 0.012
        apply_mods(o)
        jitter(o, 0.004, 51)
        setmat(o, m); flat(o); out.append((o, 'spine'))
    def box(bm):
        cube(bm, 1.0)
    pocket = new_obj(name + '_pocket', coll, box)
    xform(pocket, loc=(0.0, -0.188, 1.22), scale=(0.13, 0.012, 0.08))
    setmat(pocket, m); flat(pocket); out.append((pocket, 'spine'))
    for x in (1, -1):
        st = new_obj(name + '_astrap', coll, box)
        xform(st, loc=(0.09 * x, -0.09, 1.47), scale=(0.035, 0.18, 0.014), rot=(40, 0, 0))
        setmat(st, strap_m); flat(st); out.append((st, 'chest'))
    tie = new_obj(name + '_tie', coll, box)
    xform(tie, loc=(0, 0.15, 1.02), scale=(0.4, 0.014, 0.04))
    setmat(tie, strap_m); flat(tie); out.append((tie, 'spine'))
    return out

def grime(ob, colors, seed=1, amount=0.6):
    """Painted dirt as a colour attribute (multiplies the base colour on export via the material)."""
    rnd = random.Random(seed)
    me = ob.data
    if 'Col' not in me.color_attributes:
        me.color_attributes.new('Col', 'BYTE_COLOR', 'CORNER')
    attr = me.color_attributes['Col']
    blobs = [(Vector((rnd.uniform(-0.3, 0.3), rnd.uniform(-0.2, 0.2), rnd.uniform(0.6, 1.5))), rnd.uniform(0.05, 0.14), rnd.choice(colors)) for _ in range(26)]
    for poly in me.polygons:
        for li in poly.loop_indices:
            v = me.vertices[me.loops[li].vertex_index].co
            c = [1.0, 1.0, 1.0]
            for p, r, col in blobs:
                d = (v - p).length
                if d < r:
                    k = amount * (1 - d / r)
                    c = [c[i] * (1 - k) + col[i] * k for i in range(3)]
            attr.data[li].color = c + [1.0]

def use_vertex_color(m):
    nt = m.node_tree
    vc = nt.nodes.new('ShaderNodeVertexColor')
    vc.layer_name = 'Col'
    mix = nt.nodes.new('ShaderNodeMix')
    mix.data_type = 'RGBA'
    mix.blend_type = 'MULTIPLY'
    mix.inputs['Factor'].default_value = 1.0
    b = nt.nodes.get('Principled BSDF')
    base = list(b.inputs['Base Color'].default_value)
    mix.inputs[6].default_value = base
    nt.links.new(vc.outputs['Color'], mix.inputs[7])
    nt.links.new(mix.outputs[2], b.inputs['Base Color'])

# ---------------------------------------------------------------- characters
def character(role):
    coll = bpy.data.collections.new(role)
    bpy.context.scene.collection.children.link(coll)
    if role == 'pickpocket':
        o = dict(shirt=mat('pp_sweater', '#2a2b33', 0.9), pants=mat('pp_pants', '#25262c', 0.9), neck=mat('pp_sweater', '#2a2b33', 0.9),
                 skin=mat('skin_light', '#d6a77f', 0.6), hair=mat('hair_dark', '#1c1612', 0.7))
        build, look = 1.0, 'angry'
    elif role == 'villager':
        o = dict(shirt=mat('vl_shirt', '#cfc4a6', 0.9), pants=mat('vl_pants', '#5f5b3e', 0.9),
                 skin=mat('skin_mid', '#cf9a74', 0.6), hair=mat('hair_brown', '#3b2a1e', 0.7))
        build, look = 1.0, 'calm'
    elif role == 'jester':
        o = dict(shirt=mat('js_shirt', '#5f6b3b', 0.9), pants=mat('js_pants', '#3f3d2d', 0.9),
                 skin=mat('skin_ruddy', '#d39a78', 0.6), hair=mat('hair_grey', '#5a4a3c', 0.7))
        build, look = 1.14, 'worried'
    rig = make_rig(role + '_rig', coll)
    body = make_body(role + '_body', coll, build, o)
    head = make_head(role, coll, o, look, round_=1.08 if role == 'jester' else 1.0)
    rigid = [(p, 'head') for p in head]
    skinned = [body]

    if role == 'pickpocket':
        rigid += make_hands(role, coll, mat('glove', '#1d1d22', 0.6))
        rigid += make_boots(role, coll, mat('pp_boot', '#1f1f24', 0.55))
        rigid += beanie(role, coll, mat('pp_beanie', '#30313a', 0.95))
        rigid += face_mask(role, coll, mat('pp_mask', '#1b1c21', 0.9))
        rigid += hood_down(role, coll, o['shirt'])
        rigid += satchel(role, coll, mat('leather', '#5b4130', 0.7), mat('strap', '#3e2c20', 0.7))
    elif role == 'villager':
        rigid += make_hands(role, coll, o['skin'])
        rigid += make_boots(role, coll, mat('vl_boot', '#4a3426', 0.7), 1.05)
        rigid += flat_cap(role, coll, mat('vl_cap', '#4b4d45', 0.95))
        for ob, bone in vest(role, coll, body, mat('vl_vest', '#4a3e33', 0.9)):
            skinned.append(ob)
    elif role == 'jester':
        rigid += make_hands(role, coll, o['skin'])
        rigid += make_boots(role, coll, mat('js_boot', '#5a3f2a', 0.75), 1.12)
        rigid += flat_cap(role, coll, mat('js_cap', '#5b5240', 0.95))
        apr = mat('js_apron', '#7a5032', 0.75)
        use_vertex_color(apr)
        a = apron(role, coll, apr, mat('strap', '#3e2c20', 0.7), None)
        for ob, _ in a:
            if ob.data.materials[0] == apr:
                grime(ob, [hexcol('#3f2a1a')[:3], hexcol('#4f5a2a')[:3], hexcol('#2a1d12')[:3]], seed=hash(ob.name) % 999, amount=0.7)
        rigid += a
        use_vertex_color(o['shirt'])
        grime(body, [hexcol('#3a3020')[:3], hexcol('#6a5a3a')[:3]], seed=5, amount=0.45)
        # body has 3 slots; only shirt uses the colour attribute

    # skin the body (and vest) to the rig with automatic weights
    for ob in skinned:
        for o2 in bpy.context.selected_objects:
            o2.select_set(False)
        ob.select_set(True)
        rig.select_set(True)
        bpy.context.view_layer.objects.active = rig
        bpy.ops.object.parent_set(type='ARMATURE_AUTO')
    # stylised proportions: bigger head (and everything on it)
    HS = 1.42
    hb = Vector((0, 0.005, 1.58))
    for ob, bone in rigid:
        if bone == 'head':
            for v in ob.data.vertices:
                v.co = hb + (v.co - hb) * HS
    # rigid parts follow a bone
    for ob, bone in rigid:
        mw = ob.matrix_world.copy()
        ob.parent = rig
        ob.parent_type = 'BONE'
        ob.parent_bone = bone
        ob.matrix_world = mw
    bpy.context.view_layer.update()
    return coll, rig

def export(role, coll, rig):
    for o in bpy.context.selected_objects:
        o.select_set(False)
    for o in coll.all_objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.export_scene.gltf(filepath=os.path.join(OUT, role + '.glb'), export_format='GLB', use_selection=True,
                              export_yup=True, export_skins=True, export_animations=False, export_apply=False,
                              export_vertex_color='ACTIVE', export_draco_mesh_compression_enable=False)

if __name__ == '__main__' or True:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    built = {}
    for i, role in enumerate(('pickpocket', 'villager', 'jester')):
        coll, rig = character(role)
        built[role] = (coll, rig)
    for role, (coll, rig) in built.items():
        export(role, coll, rig)
    # space them out in the .blend so they're easy to edit side by side
    for i, (role, (coll, rig)) in enumerate(built.items()):
        rig.location.x = (i - 1) * 0.9
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, 'nightglass_characters.blend'))
    print('EXPORTED', os.listdir(OUT))
