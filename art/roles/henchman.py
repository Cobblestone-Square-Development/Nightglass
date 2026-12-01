"""Henchman: a dagger driven into a tree stump, a red ribbon tied to its grip. A glint runs up the blade."""

import math

import kit

TEAM = kit.WOLVES


def build(team):
    """Build the model on the plinth; `team` is the team-colour material."""
    bark = kit.mat("Bark", "#4e3526", rough=0.95)
    wood = kit.mat("Heartwood", "#b08560", rough=0.8)
    steel = kit.mat("Steel", "#c3c8d4", rough=0.25, metal=0.9)
    gold = kit.mat("Gold", "#b8914f", rough=0.3, metal=0.9)
    leather = kit.mat("Leather", "#2e221c", rough=0.7)
    glint = kit.mat("Glint", "#ffffff", rough=0.2, emit="#ffffff", strength=6.0)

    kit.cyl("Stump", 0.22, 0.26, (0, 0, 0.13), bark, verts=10, bevel=0.015)
    kit.cyl("StumpTop", 0.2, 0.01, (0, 0, 0.262), wood, verts=10)
    for i in range(3):
        a = math.radians(120 * i + 30)
        kit.cone(f"Root{i}", 0.07, 0.02, 0.2, (0.22 * math.cos(a), 0.22 * math.sin(a), 0.04), bark, verts=5,
                 rot=(math.radians(-70) * math.sin(a), math.radians(70) * math.cos(a), 0))

    dagger = kit.pivot("Dagger", (0, 0, 0.26))
    dagger.rotation_euler = (0, math.radians(-8), 0)
    dagger.scale = (1.5, 1.5, 1.5)
    blade = kit.cone("Blade", 0.06, 0.0, 0.42, (0, 0, 0.06), steel, verts=4, rot=(math.radians(180), 0, 0),
                     parent=dagger)
    blade.scale = (1, 0.3, 1)
    kit.box("Guard", (0.26, 0.05, 0.04), (0, 0, 0.28), gold, parent=dagger, bevel=0.008)
    kit.cyl("Grip", 0.026, 0.2, (0, 0, 0.4), leather, verts=8, parent=dagger)
    kit.ico("Pommel", 0.045, (0, 0, 0.52), gold, subdiv=1, parent=dagger)

    ribbons = []
    for i, side in enumerate((-1, 1)):
        knot = kit.pivot(f"Ribbon{i}", (0.0, -0.03, 0.36), parent=dagger)
        knot.rotation_euler = (0, math.radians(25 * side), 0)
        kit.box(f"RibbonCloth{i}", (0.04, 0.008, 0.24), (0, 0, -0.12), team, parent=knot)
        ribbons.append(knot)

    spark = kit.ico("Glint", 1.0, (0, -0.025, 0.0), glint, subdiv=1, parent=dagger)

    def sway(obj, t):
        obj.rotation_euler.y += math.radians(2) * kit.wave(t, 1)

    kit.animate(dagger, sway)

    for i, knot in enumerate(ribbons):
        def flutter(obj, t, i=i):
            obj.rotation_euler.x += math.radians(14) * kit.wave(t, 2, i * 0.3)
            obj.rotation_euler.y += math.radians(6) * kit.wave(t, 1, i * 0.5)

        kit.animate(knot, flutter)

    def run(obj, t):
        # One glint per loop, travelling up the blade in the first third.
        p = min(1.0, t / 0.33)
        obj.location.z += -0.1 + 0.36 * p
        s = 0.028 * math.sin(math.pi * p)
        obj.scale = (s, s, s)

    kit.animate(spark, run, step=1)
