"""Hunter: an arrow in the bullseye of a target on a stand. The arrow quivers from the hit."""

import math

import kit

TEAM = kit.VILLAGE


def build(team):
    """Build the model on the plinth; `team` is the team-colour material."""
    wood = kit.mat("Stand", "#5a3e2b", rough=0.85)
    straw = kit.mat("Straw", "#c9a86a", rough=1.0)
    cream = kit.mat("TargetCream", "#efe6d2", rough=0.85)
    red = kit.mat("TargetRed", "#b5452f", rough=0.85)
    shaft = kit.mat("Shaft", "#a07a4e", rough=0.7)
    feather = kit.mat("Fletching", "#f1ede4", rough=0.9)

    for side in (-1, 1):
        kit.box(f"Leg{side}", (0.04, 0.04, 0.7), (0.2 * side, 0.12, 0.33), wood, rot=(math.radians(-10), 0, 0),
                bevel=0.006)
    kit.box("BackLeg", (0.04, 0.04, 0.6), (0, 0.3, 0.27), wood, rot=(math.radians(25), 0, 0), bevel=0.006)

    target = kit.pivot("Target", (0, 0.05, 0.56))
    target.rotation_euler = (math.radians(-10), 0, 0)
    rings = ((0.3, straw, 0.06), (0.27, cream, 0.064), (0.2, red, 0.068), (0.13, cream, 0.072), (0.065, team, 0.076))
    for i, (r, m, d) in enumerate(rings):
        kit.cyl(f"Ring{i}", r, d, (0, 0, 0), m, verts=28, rot=(math.radians(90), 0, 0), parent=target)

    arrow = kit.pivot("Arrow", (0.03, -0.04, 0.02), parent=target)
    arrow.rotation_euler = (math.radians(12), 0, math.radians(-16))
    kit.cyl("ArrowShaft", 0.012, 0.42, (0, -0.21, 0), shaft, verts=6, rot=(math.radians(90), 0, 0), parent=arrow)
    for i in range(3):
        vane = kit.box(f"Vane{i}", (0.004, 0.09, 0.05), (0, -0.38, 0), feather, parent=arrow)
        vane.rotation_euler = (0, math.radians(120 * i), 0)
        vane.location.x = 0.022 * math.sin(math.radians(120 * i))
        vane.location.z = 0.022 * math.cos(math.radians(120 * i))

    def quiver(obj, t):
        # A thunk at the start of each loop, dying away.
        k = math.sin(2 * math.pi * 9 * t) * math.exp(-7 * t)
        obj.rotation_euler.x += math.radians(5) * k
        obj.rotation_euler.z += math.radians(3) * k

    kit.animate(arrow, quiver, step=1)

    def settle(obj, t):
        obj.rotation_euler.x += math.radians(1.5) * math.sin(2 * math.pi * 4 * t) * math.exp(-7 * t)

    kit.animate(target, settle, step=1)
