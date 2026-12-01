"""Villager: a cottage with a lit window and smoke curling from the chimney."""

import math

import kit

TEAM = kit.VILLAGE


def build(team):
    """Build the model on the plinth; `team` is the team-colour material."""
    wall = kit.mat("Wall", "#d9ccae", rough=0.9)
    timber = kit.mat("Timber", "#5a3e2b", rough=0.8)
    thatch = kit.mat("Thatch", "#7a5634", rough=0.95)
    brick = kit.mat("Brick", "#7d4a3f", rough=0.9)
    glow = kit.mat("Window", "#ffd59a", rough=0.4, emit=TEAM, strength=5.0)
    smoke = kit.mat("Smoke", "#b9b6c8", rough=1.0, alpha=0.75)
    grass = kit.mat("Grass", "#3d5240", rough=0.95)

    kit.cyl("Lawn", 0.56, 0.03, (0, 0, 0.015), grass, verts=16)

    # Walls, roof (a triangular prism along X), door, window, chimney.
    kit.box("House", (0.62, 0.46, 0.4), (0, 0, 0.23), wall, bevel=0.012)
    kit.box("Beam", (0.66, 0.5, 0.04), (0, 0, 0.43), timber)
    roof = kit.cyl("Roof", 0.36, 0.76, (0, 0, 0.57), thatch, verts=3, rot=(0, math.radians(-90), 0), bevel=0.015)
    roof.scale = (0.7, 1, 1)  # local X is up after the rotation: a lower pitch
    kit.box("Door", (0.13, 0.02, 0.22), (-0.14, -0.235, 0.14), timber, bevel=0.006)
    kit.box("WindowGlow", (0.14, 0.02, 0.12), (0.14, -0.235, 0.24), glow)
    kit.box("SillH", (0.17, 0.03, 0.015), (0.14, -0.24, 0.24), timber)
    kit.box("SillV", (0.015, 0.03, 0.15), (0.14, -0.24, 0.24), timber)
    kit.box("Chimney", (0.1, 0.1, 0.3), (0.2, 0.08, 0.78), brick, bevel=0.008)

    # Three puffs rise from the chimney in turn, grow, drift and fade out by shrinking.
    for i in range(3):
        puff = kit.ico(f"Smoke{i}", 1.0, (0.2, 0.08, 0.93), smoke, subdiv=2)
        puff.data.shade_smooth()

        def rise(obj, t, i=i):
            p = (t + i / 3) % 1.0
            obj.location.z += 0.55 * p
            obj.location.x += 0.12 * p + 0.03 * math.sin(p * 2 * math.pi)
            s = 0.05 + 0.1 * p
            s *= math.sin(math.pi * p) ** 0.6
            obj.scale = (s, s, s)
            obj.rotation_euler.z = p * math.pi

        kit.animate(puff, rise, step=1)
