"""Pickpocket: a drawstring coin pouch. A coin flips up out of it and drops back in."""

import math

import kit

TEAM = kit.VILLAGE


def build(team):
    """Build the model on the plinth; `team` is the team-colour material."""
    leather = kit.mat("Pouch", "#7a4e2e", rough=0.85)
    gold = kit.mat("Coin", "#f0c060", rough=0.3, metal=0.45)

    pouch = kit.pivot("Pouch", (0, 0, 0))
    body = kit.ico("Bag", 0.22, (0, 0, 0.2), leather, subdiv=2, scale=(1.0, 0.95, 1.0), parent=pouch)
    body.data.shade_smooth()
    kit.cone("Neck", 0.09, 0.14, 0.13, (0, 0, 0.45), leather, verts=10, parent=pouch)
    kit.torus("Tie", 0.095, 0.02, (0, 0, 0.41), team, segs=16, ring=6, parent=pouch)
    for side in (-1, 1):
        cord = kit.box(f"Cord{side}", (0.02, 0.02, 0.14), (0.08 * side, -0.07, 0.35), team, parent=pouch)
        cord.rotation_euler = (math.radians(10), math.radians(-30 * side), 0)

    for i, (x, y, tilt) in enumerate(((-0.3, -0.18, 8), (-0.22, -0.3, -12), (0.28, -0.2, 5))):
        kit.cyl(f"Spilled{i}", 0.06, 0.018, (x, y, 0.012), gold, verts=16, rot=(math.radians(tilt), 0, 0))

    coin = kit.cyl("Coin", 0.065, 0.016, (0, 0, 0.48), gold, verts=16, rot=(math.radians(90), 0, 0))

    def toss(obj, t):
        # Up and over in the first 60% of the loop, three flips, then rest in the neck of the pouch.
        if t < 0.6:
            p = t / 0.6
            obj.location.z += 0.36 * 4 * p * (1 - p)
            obj.location.x += 0.05 * math.sin(math.pi * p)
            obj.rotation_euler.y += 6 * math.pi * p
        else:
            obj.location.z -= 0.06

    kit.animate(coin, toss, step=1)

    def squash(obj, t):
        d = t - 0.62
        if 0 <= d < 0.12:
            k = math.sin(math.pi * d / 0.12)
            obj.scale = (1 + 0.06 * k, 1 + 0.06 * k, 1 - 0.08 * k)

    kit.animate(pouch, squash, step=1)
