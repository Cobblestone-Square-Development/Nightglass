"""Seer: a crystal ball on a brass stand with an eye inside, rings orbiting. The eye looks around."""

import math

import kit

TEAM = kit.VILLAGE


def build(team):
    """Build the model on the plinth; `team` is the team-colour material."""
    brass = kit.mat("Brass", "#b8914f", rough=0.35, metal=0.85)
    glass = kit.mat("Crystal", "#b9c6ff", rough=0.05, emit="#7f90ff", strength=0.25, alpha=0.2)
    iris = kit.mat("Iris", "#ffb347", rough=0.3, emit="#ff9a1f", strength=2.0)
    white = kit.mat("EyeWhite", "#f4efe2", rough=0.5, emit="#f4efe2", strength=0.4)
    pupil = kit.mat("Pupil", "#120f18", rough=0.3)

    # Stand: foot, stem and three claws.
    kit.cyl("Foot", 0.24, 0.06, (0, 0, 0.03), brass, verts=12, bevel=0.01)
    kit.cone("Stem", 0.1, 0.05, 0.2, (0, 0, 0.16), brass, verts=8)
    kit.torus("Cradle", 0.15, 0.025, (0, 0, 0.27), brass, segs=16, ring=6)
    for i in range(3):
        a = math.radians(90 + 120 * i)
        kit.cone(f"Claw{i}", 0.035, 0.0, 0.22, (0.17 * math.cos(a), 0.17 * math.sin(a), 0.36), brass, verts=4,
                 rot=(math.radians(-25) * math.sin(a), math.radians(25) * math.cos(a), 0))

    orb = kit.pivot("Orb", (0, 0, 0.62))
    kit.ico("Ball", 0.34, (0, 0, 0), glass, subdiv=2, parent=orb)

    look = kit.pivot("Look", (0, 0, 0), parent=orb)
    kit.ico("Sclera", 0.15, (0, 0, 0), white, subdiv=2, scale=(1, 0.7, 1), parent=look)
    kit.cyl("IrisDisc", 0.09, 0.02, (0, -0.105, 0), iris, verts=16, rot=(math.radians(90), 0, 0), parent=look)
    kit.cyl("PupilDisc", 0.04, 0.02, (0, -0.115, 0), pupil, verts=12, rot=(math.radians(90), 0, 0), parent=look)

    rings = []
    for i, (tilt, r) in enumerate(((20, 0.46), (-35, 0.52))):
        p = kit.pivot(f"Orbit{i}", (0, 0, 0), parent=orb)
        p.rotation_euler = (math.radians(tilt), math.radians(tilt / 2), 0)
        kit.torus(f"Ring{i}", r, 0.008, (0, 0, 0), team, segs=48, ring=4, parent=p)
        kit.ico(f"Mote{i}", 0.03, (r, 0, 0), iris, subdiv=1, parent=p)
        rings.append(p)

    def bob(obj, t):
        obj.location.z += 0.03 * kit.wave(t, 1)

    kit.animate(orb, bob)

    def glance(obj, t):
        # Look left, hold, look right, hold.
        obj.rotation_euler.z += math.radians(28) * max(-1, min(1, 1.6 * kit.wave(t, 1)))
        obj.rotation_euler.x += math.radians(8) * kit.wave(t, 2, 0.1)

    kit.animate(look, glance)

    for i, ring in enumerate(rings):
        direction = 1 if i == 0 else -1

        def spin(obj, t, direction=direction):
            obj.rotation_euler.z += kit.turn(t, direction)

        kit.animate(ring, spin, step=1)
