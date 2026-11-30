"""Wolf Shaman: a gnarled staff crowned with a crescent moon, feathers tied below it. An all-seeing eye
circles the staff."""

import math

import kit

TEAM = kit.WOLVES


def build():
    team = kit.plinth(TEAM)
    wood = kit.mat("Staff", "#4b3324", rough=0.9)
    bone = kit.mat("Bone", "#e7dfcc", rough=0.6)
    moon = kit.mat("Moon", "#f3ecd6", rough=0.4, emit="#f3ecd6", strength=1.5)
    feather = kit.mat("Feather", "#3a3d4a", rough=0.8)
    eye = kit.mat("Eye", "#ffb347", rough=0.3, emit="#ff9a1f", strength=3.0)
    pupil = kit.mat("Pupil", "#120f18", rough=0.3)

    # Rocks at the foot of the staff.
    for i, (x, y, r) in enumerate(((0.12, 0.05, 0.08), (-0.1, 0.08, 0.06), (0.02, -0.12, 0.07))):
        kit.ico(f"Rock{i}", r, (x, y, r * 0.6), kit.mat("Rock", "#3b3f50", rough=0.95), subdiv=1)

    staff = kit.pivot("Staff", (0, 0, 0))
    kit.cyl("Shaft", 0.045, 1.0, (0, 0, 0.5), wood, verts=8, parent=staff)
    for i, z in enumerate((0.35, 0.62)):
        kit.torus(f"Wrap{i}", 0.05, 0.014, (0, 0, z), team, segs=12, ring=4, parent=staff)

    # Crescent: a disc with an offset disc cut out of it.
    crescent = kit.cyl("Crescent", 0.17, 0.04, (0, 0, 1.12), moon, verts=24, rot=(math.radians(90), 0, 0), parent=staff)
    hole = kit.cyl("CrescentCut", 0.15, 0.1, (0.08, 0, 1.17), None, verts=24, rot=(math.radians(90), 0, 0), parent=staff)
    kit.cut(crescent, hole)
    kit.ico("Skull", 0.085, (0, 0, 0.98), bone, subdiv=1, scale=(1, 0.9, 0.8), parent=staff)
    for s in (-1, 1):
        kit.ico(f"Socket{s}", 0.02, (0.03 * s, -0.07, 0.99), kit.mat("Socket", "#120f18"), subdiv=1, parent=staff)

    feathers = []
    for i, side in enumerate((-1, 1)):
        knot = kit.pivot(f"Tie{i}", (0.03 * side, 0, 0.9), parent=staff)
        knot.rotation_euler = (0, math.radians(18 * side), 0)
        f = kit.ico(f"Feather{i}", 0.05, (0, 0, -0.12), feather, subdiv=1, scale=(0.45, 0.15, 2.0), parent=knot)
        kit.ico(f"Tip{i}", 0.02, (0, 0, -0.22), team, subdiv=1, parent=knot)
        feathers.append(knot)

    orbit = kit.pivot("Orbit", (0, 0, 0.72))
    seer = kit.pivot("Eye", (0.32, 0, 0), parent=orbit)  # the pupil faces outwards
    kit.ico("EyeBall", 0.07, (0, 0, 0), eye, subdiv=2, parent=seer)
    kit.ico("EyePupil", 0.03, (0.06, 0, 0), pupil, subdiv=1, scale=(0.5, 1, 1.4), parent=seer)

    def sway(obj, t):
        obj.rotation_euler.y += math.radians(3) * kit.wave(t, 1)

    kit.animate(staff, sway)

    for i, knot in enumerate(feathers):
        def flutter(obj, t, i=i):
            obj.rotation_euler.x += math.radians(12) * kit.wave(t, 2, i * 0.3)

        kit.animate(knot, flutter)

    def circle(obj, t):
        obj.rotation_euler.z += 2 * math.pi * t
        obj.location.z += 0.05 * kit.wave(t, 2)

    kit.animate(orbit, circle, step=1)
    return team
