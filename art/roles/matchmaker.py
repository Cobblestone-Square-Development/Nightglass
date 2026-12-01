"""Matchmaker: two gold rings linked together, turning above a cushion, tied with a red thread."""

import math

import kit

TEAM = kit.VILLAGE


def build(team):
    """Build the model on the plinth; `team` is the team-colour material."""
    gold = kit.mat("Gold", "#e0b25a", rough=0.25, metal=0.9)
    cushion = kit.mat("Cushion", "#5a2a4a", rough=0.8)
    thread = kit.mat("Thread", "#d9475a", rough=0.6, emit="#d9475a", strength=0.6)
    gem = kit.mat("Gem", "#bfe4ff", rough=0.05, emit="#9fd0ff", strength=1.5)

    kit.box("Cushion", (0.46, 0.46, 0.12), (0, 0, 0.06), cushion, bevel=0.04)
    for i in range(4):
        a = math.radians(45 + 90 * i)
        kit.ico(f"Tassel{i}", 0.03, (0.23 * math.sqrt(2) * math.cos(a) * 0.95, 0.23 * math.sqrt(2) * math.sin(a) * 0.95, 0.06),
                team, subdiv=1)

    rings = kit.pivot("Rings", (0, 0, 0.55))
    for i, (x, tilt) in enumerate(((-0.1, 20), (0.1, -20))):
        p = kit.pivot(f"Ring{i}", (x, 0, 0), parent=rings)
        p.rotation_euler = (math.radians(90), math.radians(tilt), math.radians(90 if i else 0))
        kit.torus(f"Band{i}", 0.17, 0.028, (0, 0, 0), gold, segs=32, ring=8, parent=p)
    kit.ico("Gem", 0.05, (-0.1, 0, 0.2), gem, subdiv=1, parent=rings)

    # A thread looping from the cushion up to the rings.
    for i in range(6):
        z = 0.14 + i * 0.065
        kit.ico(f"Thread{i}", 0.014, (0.03 * math.sin(i * 1.4), 0.03 * math.cos(i * 1.4), z), thread, subdiv=1)

    def turn(obj, t):
        obj.rotation_euler.z += kit.turn(t)
        obj.location.z += 0.04 * kit.wave(t, 2)

    kit.animate(rings, turn, step=1)
