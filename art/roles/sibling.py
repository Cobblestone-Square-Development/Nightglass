"""Sibling: two small figures in matching scarves, side by side, leaning in to each other."""

import math

import kit

TEAM = kit.VILLAGE


def figure(name, x, cloak, skin, scarf, height, side):
    p = kit.pivot(name, (x, 0, 0))
    p.scale = (height, height, height)
    kit.cone(f"{name}Body", 0.16, 0.07, 0.42, (0, 0, 0.21), cloak, verts=8, parent=p, bevel=0.01)
    head = kit.ico(f"{name}Head", 0.12, (0, 0, 0.53), skin, subdiv=2, parent=p)
    head.data.shade_smooth()
    kit.torus(f"{name}Scarf", 0.075, 0.03, (0, 0, 0.42), scarf, segs=12, ring=6, parent=p)
    tail = kit.box(f"{name}ScarfTail", (0.04, 0.02, 0.14), (0.05 * side, -0.07, 0.34), scarf, parent=p)
    tail.rotation_euler = (0, math.radians(15 * side), 0)
    for s in (-1, 1):
        kit.ico(f"{name}Eye{s}", 0.014, (0.04 * s, -0.11, 0.55), kit.mat("Ink", "#1a1620", rough=0.4), subdiv=1,
                parent=p)
    return p


def build(team):
    """Build the model on the plinth; `team` is the team-colour material."""
    skin = kit.mat("Skin", "#e8c9a0", rough=0.6)
    left = figure("Elder", -0.17, kit.mat("CloakRust", "#9c5b3c", rough=0.85), skin, team, 1.0, 1)
    right = figure("Younger", 0.17, kit.mat("CloakBlue", "#566a9c", rough=0.85), skin, team, 0.84, -1)

    for fig, side, phase in ((left, 1, 0.0), (right, -1, 0.5)):
        def lean(obj, t, side=side, phase=phase):
            obj.location.z += 0.02 * max(0.0, kit.wave(t, 2, phase))
            obj.rotation_euler.y += math.radians(7) * side * (0.5 + 0.5 * kit.wave(t, 1, phase / 2))

        kit.animate(fig, lean)
