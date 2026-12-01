"""Gravedigger: a shovel stuck in a fresh mound beside a gravestone, fireflies drifting round."""

import math

import kit

TEAM = kit.VILLAGE


def build(team):
    """Build the model on the plinth; `team` is the team-colour material."""
    earth = kit.mat("Earth", "#4a3628", rough=1.0)
    stone = kit.mat("Gravestone", "#8d8a99", rough=0.9)
    ink = kit.mat("Engraving", "#3a3846", rough=0.9)
    iron = kit.mat("Iron", "#9aa0ab", rough=0.35, metal=0.75)
    wood = kit.mat("Handle", "#7a5634", rough=0.8)
    firefly = kit.mat("Firefly", "#fff1c4", rough=0.4, emit=TEAM, strength=5.0)

    kit.ico("Mound", 0.32, (0.05, 0.02, 0.0), earth, subdiv=2, scale=(1.25, 1.0, 0.4))

    grave = kit.pivot("Grave", (-0.15, 0.2, 0.0))
    grave.rotation_euler = (math.radians(-4), math.radians(6), 0)
    kit.box("Slab", (0.26, 0.08, 0.3), (0, 0, 0.17), stone, parent=grave, bevel=0.015)
    kit.cyl("SlabTop", 0.13, 0.08, (0, 0, 0.32), stone, verts=16, rot=(math.radians(90), 0, 0), parent=grave)
    kit.box("CrossV", (0.03, 0.01, 0.14), (0, -0.041, 0.25), ink, parent=grave)
    kit.box("CrossH", (0.09, 0.01, 0.03), (0, -0.041, 0.28), ink, parent=grave)

    shovel = kit.pivot("Shovel", (0.22, -0.06, 0.06))
    shovel.rotation_euler = (math.radians(8), math.radians(-14), 0)
    kit.box("Spade", (0.14, 0.02, 0.17), (0, 0, 0.04), iron, parent=shovel, bevel=0.006)
    kit.cyl("Shaft", 0.018, 0.5, (0, 0, 0.37), wood, verts=8, parent=shovel)
    kit.box("Grip", (0.12, 0.03, 0.03), (0, 0, 0.63), wood, parent=shovel, bevel=0.006)

    def rock(obj, t):
        obj.rotation_euler.y += math.radians(2.5) * kit.wave(t, 1)

    kit.animate(shovel, rock)

    for i in range(2):
        orbit = kit.pivot(f"Orbit{i}", (0.0, 0.0, 0.5 + 0.15 * i))
        fly = kit.ico(f"Firefly{i}", 0.022, (0.32 - 0.06 * i, 0, 0), firefly, subdiv=1, parent=orbit)
        direction = 1 if i == 0 else -1

        def circle(obj, t, direction=direction, i=i):
            obj.rotation_euler.z += kit.turn(t, direction) + i * math.pi

        kit.animate(orbit, circle, step=1)

        def hover(obj, t, i=i):
            obj.location.z += 0.06 * kit.wave(t, 3, i * 0.4)

        kit.animate(fly, hover)
