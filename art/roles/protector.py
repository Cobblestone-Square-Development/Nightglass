"""Protector: a heater shield standing upright with a cross on its face. Rings of light rise around it
like a ward."""

import math

import kit

TEAM = kit.VILLAGE


def build(team):
    """Build the model on the plinth; `team` is the team-colour material."""
    steel = kit.mat("Steel", "#b3b9c8", rough=0.3, metal=0.85)
    oak = kit.mat("Oak", "#6a472c", rough=0.8)
    glow = kit.mat("Ward", "#ffd28a", rough=0.2, emit="#ffd28a", strength=2.0)

    shield = kit.pivot("Shield", (0, 0, 0.02))
    # Heater shape: a square top over a round bottom, both flattened front to back.
    kit.box("Upper", (0.5, 0.08, 0.34), (0, 0, 0.75), oak, parent=shield, bevel=0.02)
    kit.cyl("Lower", 0.25, 0.08, (0, 0, 0.58), oak, verts=24, rot=(math.radians(90), 0, 0), parent=shield)
    kit.box("Rim", (0.54, 0.1, 0.04), (0, 0, 0.93), steel, parent=shield, bevel=0.01)
    kit.box("CrossV", (0.07, 0.04, 0.56), (0, -0.05, 0.62), team, parent=shield)
    kit.box("CrossH", (0.4, 0.04, 0.07), (0, -0.05, 0.74), team, parent=shield)
    kit.ico("Boss", 0.06, (0, -0.07, 0.74), steel, subdiv=2, scale=(1, 0.5, 1), parent=shield)
    kit.box("Spike", (0.05, 0.05, 0.25), (0, 0, 0.2), steel, parent=shield)

    def stand(obj, t):
        obj.rotation_euler.z += math.radians(12) * kit.wave(t, 1)

    kit.animate(shield, stand)

    for i in range(2):
        ring = kit.torus(f"WardRing{i}", 0.5, 0.012, (0, 0, 0.05), glow, segs=40, ring=4)

        def rise(obj, t, i=i):
            u = (t * 2 + i * 0.5) % 1.0
            obj.location.z += 0.9 * u
            s = (1.0 - 0.35 * u) * math.sin(math.pi * u) ** 0.3
            obj.scale = (s, s, s)

        kit.animate(ring, rise, step=1)
