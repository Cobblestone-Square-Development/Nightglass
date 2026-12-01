"""Meddler: two face-down cards that swap places, twice a loop."""

import math

import kit

TEAM = kit.VILLAGE


def smooth(x):
    x = max(0.0, min(1.0, x))
    return x * x * (3 - 2 * x)


def build(team):
    """Build the model on the plinth; `team` is the team-colour material."""
    backs = (kit.mat("CardBackBlue", "#2b3a6e", rough=0.6), kit.mat("CardBackPlum", "#5a2b4e", rough=0.6))
    wood = kit.mat("Stand", "#5a3e2b", rough=0.85)
    edge = kit.mat("CardEdge", "#efe6d2", rough=0.6)
    moon = kit.mat("Moon", kit.MOON, rough=0.6, emit=kit.MOON, strength=0.8)

    kit.cyl("Pedestal", 0.1, 0.3, (0, 0, 0.15), wood, verts=10, bevel=0.01)
    kit.cyl("PedestalFoot", 0.18, 0.05, (0, 0, 0.025), wood, verts=10, bevel=0.01)
    swap = kit.pivot("Swap", (0, 0, 0.66))
    swap.scale = (1.35, 1.35, 1.35)
    for i, x in enumerate((-0.19, 0.19)):
        card = kit.pivot(f"Card{i}", (x, 0, 0), parent=swap)
        kit.box(f"Border{i}", (0.27, 0.018, 0.39), (0, 0, 0), edge, parent=card, bevel=0.01)
        kit.box(f"Back{i}", (0.23, 0.022, 0.35), (0, 0, 0), backs[i], parent=card)
        for face, y in (("Front", -0.012), ("Rear", 0.012)):
            kit.cyl(f"Moon{face}{i}", 0.05, 0.004, (0, y, 0.02), moon, verts=20,
                    rot=(math.radians(90), 0, 0), parent=card)
        kit.torus(f"Rim{i}", 0.085, 0.006, (0, 0, 0.02), team, segs=24, ring=4,
                  rot=(math.radians(90), 0, 0), parent=card)

    def turn(obj, t):
        # Two half-turns per loop, each in the first 60% of its half, then a rest.
        seg = t * 2
        k = min(1, int(seg))
        f = seg - k if t < 1 else 1.0
        e = smooth(f / 0.6)
        obj.rotation_euler.z += math.pi * (k + e) if t < 1 else 2 * math.pi
        obj.location.z += 0.08 * math.sin(math.pi * e) if t < 1 else 0

    kit.animate(swap, turn, step=1)
