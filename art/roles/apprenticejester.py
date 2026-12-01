"""Apprentice Jester: a small two-pointed cap on a little head, juggling three balls (not very well)."""

import math

import kit

TEAM = kit.SOLO


def build(team):
    """Build the model on the plinth; `team` is the team-colour material."""
    skin = kit.mat("Face", "#f1e6d8", rough=0.5)
    gold = kit.mat("Gold", "#e0b25a", rough=0.3, metal=0.8)
    violet = kit.mat("Violet", "#7a4fc0", rough=0.7)
    ink = kit.mat("Ink", "#1a1620", rough=0.4)
    ball_mats = [team, gold, kit.mat("Ball", "#f3ecd6", rough=0.4)]

    root = kit.pivot("Root")
    root.scale = (1.5, 1.5, 1.5)

    kit.cone("Body", 0.18, 0.1, 0.3, (0, 0, 0.15), violet, verts=8, parent=root)
    kit.torus("Collar", 0.11, 0.03, (0, 0, 0.3), gold, segs=16, ring=4, parent=root)

    head = kit.pivot("Head", (0, 0, 0.42), parent=root)
    kit.ico("Skull", 0.13, (0, 0, 0), skin, subdiv=2, parent=head).data.shade_smooth()
    for s in (-1, 1):
        kit.ico(f"Eye{s}", 0.02, (0.045 * s, -0.115, 0.02), ink, subdiv=1, parent=head)
    kit.ico("Mouth", 0.022, (0, -0.12, -0.045), ink, subdiv=1, scale=(1, 0.5, 0.6), parent=head)
    kit.torus("Band", 0.12, 0.025, (0, 0, 0.08), gold, segs=16, ring=4, parent=head)
    points = []
    for i, yaw in enumerate((-50, 50)):
        p = kit.pivot(f"Point{i}", (0.06 * math.sin(math.radians(yaw)), 0, 0.1), parent=head)
        p.rotation_euler = (0, math.radians(yaw), 0)
        kit.cone(f"Cone{i}", 0.06, 0.015, 0.24, (0, 0, 0.12), team if i == 0 else violet, verts=8, parent=p)
        kit.ico(f"Bell{i}", 0.035, (0, 0, 0.25), gold, subdiv=1, parent=p)
        points.append(p)

    # Three balls on one arc in front of the face, a third of a loop apart.
    balls = []
    for i in range(3):
        balls.append(kit.ico(f"Ball{i}", 0.04, (0, -0.22, 0.5), ball_mats[i], subdiv=2, parent=root))

    for i, ball in enumerate(balls):
        def juggle(obj, t, i=i):
            u = (t * 2 + i / 3) % 1.0
            obj.location.x += 0.17 * math.cos(2 * math.pi * u)
            obj.location.z += 0.26 * abs(math.sin(math.pi * u)) * (1 if u < 0.5 else 0.6) - 0.1

        kit.animate(ball, juggle, step=1)

    def nod(obj, t):
        obj.rotation_euler.y += math.radians(8) * kit.wave(t, 2)

    kit.animate(head, nod)
    for i, p in enumerate(points):
        def wobble(obj, t, i=i):
            obj.rotation_euler.x += math.radians(12) * kit.wave(t, 2, i * 0.5)

        kit.animate(p, wobble)
