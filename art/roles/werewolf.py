"""Werewolf: a wolf's head with glowing eyes, against a crescent moon. Breathes, glances, blinks."""

import math

import kit

TEAM = kit.WOLVES


def build():
    team = kit.plinth(TEAM)
    fur = kit.mat("Fur", "#4b4757", rough=0.9)
    fur_light = kit.mat("FurLight", "#8f8a9c", rough=0.9)
    dark = kit.mat("Nose", "#141218", rough=0.4)
    eye = kit.mat("Eyes", "#ff4a5e", rough=0.3, emit="#ff2238", strength=2.5)
    moon = kit.mat("Moon", kit.MOON, rough=0.7, emit=kit.MOON, strength=0.6)

    # Crescent moon behind the head.
    sky = kit.pivot("MoonPivot", (-0.22, 0.5, 1.12))
    disc = kit.cyl("Moon", 0.3, 0.05, (0, 0, 0), moon, verts=32, rot=(math.radians(90), 0, 0), parent=sky)
    bite = kit.cyl("MoonBite", 0.26, 0.2, (0.13, 0, 0.07), None, verts=32, rot=(math.radians(90), 0, 0), parent=sky)
    kit.cut(disc, bite)

    # Shoulders, with tufts of fur round the neck.
    kit.cone("Shoulders", 0.36, 0.17, 0.3, (0, 0, 0.15), fur, verts=9)
    for i in range(9):
        a = math.radians(40 * i + 20)
        kit.cone(f"Tuft{i}", 0.07, 0.0, 0.2, (0.2 * math.cos(a), 0.2 * math.sin(a), 0.3), fur_light if i % 2 else fur,
                 verts=4, rot=(math.radians(-55) * math.sin(a), math.radians(55) * math.cos(a), 0))

    head = kit.pivot("Head", (0, -0.02, 0.42))
    kit.ico("Skull", 0.3, (0, 0, 0.2), fur, subdiv=1, scale=(1.0, 1.05, 0.95), parent=head)
    kit.ico("Cheeks", 0.22, (0, -0.12, 0.1), fur_light, subdiv=1, scale=(1.15, 0.9, 0.7), parent=head)
    # Snout points at the camera (-Y).
    kit.cone("Snout", 0.15, 0.07, 0.34, (0, -0.33, 0.12), fur_light, verts=6,
             rot=(math.radians(97), 0, 0), parent=head)
    kit.ico("NoseTip", 0.055, (0, -0.5, 0.15), dark, subdiv=1, parent=head)
    for side in (-1, 1):
        kit.cone(f"Ear{'LR'[side > 0]}", 0.1, 0.0, 0.26, (0.17 * side, 0.03, 0.47), fur, verts=4,
                 rot=(math.radians(-10), math.radians(18 * side), 0), parent=head)
        kit.ico(f"Eye{'LR'[side > 0]}", 0.045, (0.12 * side, -0.24, 0.27), eye, subdiv=1,
                scale=(1.3, 0.6, 0.8), rot=(0, 0, math.radians(-20 * side)), parent=head)

    eyes = [o for o in head.children if o.name.startswith("Eye")]

    def breathe(obj, t):
        obj.location.z += 0.015 * kit.wave(t, 2)
        obj.rotation_euler.z += math.radians(10) * kit.wave(t, 1)
        obj.rotation_euler.x += math.radians(3) * kit.wave(t, 2, 0.25)

    kit.animate(head, breathe)

    def blink(obj, t):
        # One quick blink about two thirds of the way through.
        d = abs(t - 0.66)
        if d < 0.03:
            obj.scale.z *= 0.1 + 0.9 * (d / 0.03)

    for e in eyes:
        kit.animate(e, blink, step=1)

    def drift(obj, t):
        obj.location.z += 0.03 * kit.wave(t, 1, 0.1)

    kit.animate(sky, drift)
    return team
