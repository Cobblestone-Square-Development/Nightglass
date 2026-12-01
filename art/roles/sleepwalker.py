"""Sleepwalker: a sleeping head in a nightcap on a pillow, breathing, with Zs drifting up."""

import math

import kit

TEAM = kit.VILLAGE


def letter_z(name, material, loc):
    z = kit.pivot(name, loc)
    kit.box(f"{name}Top", (0.12, 0.02, 0.025), (0, 0, 0.06), material, parent=z)
    kit.box(f"{name}Bottom", (0.12, 0.02, 0.025), (0, 0, -0.06), material, parent=z)
    kit.box(f"{name}Slash", (0.165, 0.02, 0.025), (0, 0, 0), material, rot=(0, math.radians(-45), 0), parent=z)
    return z


def build(team):
    """Build the model on the plinth; `team` is the team-colour material."""
    linen = kit.mat("Pillow", "#d8d4ea", rough=0.9)
    skin = kit.mat("Skin", "#e8c9a0", rough=0.6)
    cap = kit.mat("Nightcap", "#5b6ea8", rough=0.85)
    white = kit.mat("CapTrim", "#f1ede4", rough=0.9)
    ink = kit.mat("Ink", "#1a1620", rough=0.4)
    glow = kit.mat("Dream", kit.MOON, rough=0.5, emit=TEAM, strength=2.0)

    pillow = kit.ico("Pillow", 0.3, (0, 0.02, 0.11), linen, subdiv=2, scale=(1.35, 0.95, 0.36))
    pillow.data.shade_smooth()

    sleeper = kit.pivot("Sleeper", (0, 0, 0.3))
    head = kit.ico("Head", 0.17, (0, 0, 0), skin, subdiv=2, parent=sleeper)
    head.data.shade_smooth()
    for s in (-1, 1):
        kit.box(f"Lid{s}", (0.055, 0.012, 0.012), (0.06 * s, -0.162, 0.01), ink, parent=sleeper)
    tilt = math.radians(-60)
    direction = (math.sin(tilt), 0, math.cos(tilt))
    base = (0.04, 0, 0.11)
    kit.torus("CapBand", 0.13, 0.03, base, white, rot=(0, tilt, 0), segs=16, ring=6, parent=sleeper)
    centre = tuple(b + d * 0.19 for b, d in zip(base, direction))
    kit.cone("Cap", 0.135, 0.0, 0.38, centre, cap, verts=10, rot=(0, tilt, 0), parent=sleeper)
    tip = tuple(b + d * 0.38 for b, d in zip(base, direction))
    kit.ico("Pompom", 0.05, tip, white, subdiv=1, parent=sleeper)

    def breathe(obj, t):
        k = kit.wave(t, 2)
        obj.scale = (1 + 0.025 * k, 1 + 0.025 * k, 1 + 0.035 * k)
        obj.location.z += 0.008 * k

    kit.animate(sleeper, breathe)

    for i in range(3):
        z = letter_z(f"Z{i}", glow, (0.18, -0.05, 0.5))

        def drift(obj, t, i=i):
            p = (t + i / 3) % 1.0
            obj.location.z += 0.5 * p
            obj.location.x += 0.15 * p + 0.04 * math.sin(2 * math.pi * p)
            s = (0.5 + 0.7 * p) * math.sin(math.pi * p) ** 0.5
            obj.scale = (s, s, s)
            obj.rotation_euler.y += math.radians(-15) * math.sin(2 * math.pi * p)

        kit.animate(z, drift, step=1)
