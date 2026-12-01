"""Jester: a grinning head in a three-pointed cap with bells, and a ruff. The head tilts; the points wobble."""

import math

import kit

TEAM = kit.SOLO


def build(team):
    """Build the model on the plinth; `team` is the team-colour material."""
    skin = kit.mat("Face", "#f1e6d8", rough=0.5)
    gold = kit.mat("Gold", "#e0b25a", rough=0.3, metal=0.8)
    violet = kit.mat("Violet", "#7a4fc0", rough=0.7)
    ink = kit.mat("Ink", "#1a1620", rough=0.4)
    blush = kit.mat("Blush", "#e48a9a", rough=0.6)

    # Ruff of alternating points.
    for i in range(12):
        a = math.radians(30 * i)
        kit.cone(f"Ruff{i}", 0.07, 0.0, 0.2, (0.16 * math.cos(a), 0.16 * math.sin(a), 0.2),
                 gold if i % 2 else team, verts=4,
                 rot=(math.radians(-80) * math.sin(a), math.radians(80) * math.cos(a), 0))
    kit.cone("Neck", 0.12, 0.08, 0.2, (0, 0, 0.1), violet, verts=8)

    head = kit.pivot("Head", (0, 0, 0.36))
    face = kit.ico("Skull", 0.19, (0, 0, 0.08), skin, subdiv=2, parent=head)
    face.data.shade_smooth()
    for s in (-1, 1):
        kit.ico(f"Eye{s}", 0.022, (0.065 * s, -0.17, 0.12), ink, subdiv=1, parent=head)
        kit.ico(f"Cheek{s}", 0.035, (0.11 * s, -0.14, 0.04), blush, subdiv=1, scale=(1, 0.5, 0.8), parent=head)
    smile = kit.torus("Smile", 0.07, 0.013, (0, -0.165, 0.03), ink, rot=(math.radians(90), 0, 0), segs=16, ring=4,
                      parent=head)
    lid = kit.box("SmileCut", (0.2, 0.1, 0.08), (0, -0.165, 0.075), None, parent=head)
    kit.cut(smile, lid)

    kit.torus("Band", 0.17, 0.035, (0, 0, 0.17), gold, segs=20, ring=6, parent=head)

    points = []
    for i, (yaw, pitch, mat) in enumerate(((-55, 0, team), (0, -25, gold), (55, 0, team))):
        p = kit.pivot(f"Point{i}", (0.09 * math.sin(math.radians(yaw)), 0.0, 0.2), parent=head)
        p.rotation_euler = (math.radians(pitch), math.radians(yaw), 0)
        kit.cone(f"Cone{i}", 0.08, 0.02, 0.32, (0, 0, 0.16), mat, verts=8, parent=p)
        kit.ico(f"Bell{i}", 0.045, (0, 0, 0.34), gold, subdiv=1, parent=p)
        points.append(p)

    def cheek(obj, t):
        obj.rotation_euler.y += math.radians(10) * kit.wave(t, 1)
        obj.location.z += 0.015 * abs(kit.wave(t, 2))

    kit.animate(head, cheek)

    for i, p in enumerate(points):
        def wobble(obj, t, i=i):
            obj.rotation_euler.x += math.radians(10) * kit.wave(t, 2, i * 0.33)
            obj.rotation_euler.y += math.radians(6) * kit.wave(t, 2, i * 0.33 + 0.25)

        kit.animate(p, wobble)
