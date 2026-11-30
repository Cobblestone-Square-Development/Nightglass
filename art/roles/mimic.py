"""Mimic: a porcelain mask on a stand, and a ghostly copy of it that slides out and back."""

import math

import kit

TEAM = kit.VILLAGE


def mask(name, material, parent):
    face = kit.ico(f"{name}Face", 0.26, (0, 0, 0), material, subdiv=2, scale=(0.85, 0.35, 1.05), parent=parent)
    face.data.shade_smooth()
    for side in (-1, 1):
        eye = kit.cyl(f"{name}EyeHole{'LR'[side > 0]}", 0.05, 0.5, (0.09 * side, 0, 0.06), None, verts=12,
                      rot=(math.radians(90), 0, 0), parent=parent)
        eye.scale = (1.3, 0.8, 1)
        kit.cut(face, eye)
    mouth = kit.box(f"{name}Mouth", (0.13, 0.5, 0.025), (0, 0, -0.12), None, parent=parent)
    kit.cut(face, mouth)
    return face


def build():
    team = kit.plinth(TEAM)
    porcelain = kit.mat("Porcelain", "#efe9dc", rough=0.3)
    ghost = kit.mat("Ghost", "#cdbdff", rough=0.2, emit=kit.SOLO, strength=0.8, alpha=0.35)
    brass = kit.mat("Brass", "#b8914f", rough=0.35, metal=0.85)

    kit.cyl("Foot", 0.2, 0.05, (0, 0, 0.025), brass, verts=12, bevel=0.01)
    kit.cyl("Rod", 0.022, 0.45, (0, 0.03, 0.27), brass, verts=8)
    kit.torus("Collar", 0.05, 0.015, (0, 0.03, 0.47), team, segs=12, ring=4)

    real = kit.pivot("Mask", (0, 0, 0.72))
    mask("Mask", porcelain, real)
    copy = kit.pivot("Copy", (0, 0.02, 0.72))
    copy.scale = (1.02, 1.02, 1.02)
    mask("Copy", ghost, copy)

    def drift(obj, t):
        out = 0.5 - 0.5 * math.cos(2 * math.pi * t)          # 0 -> 1 -> 0
        obj.location.x += 0.3 * out
        obj.location.y += 0.08 * out
        obj.location.z += 0.05 * math.sin(math.pi * out)
        obj.rotation_euler.z += math.radians(-25) * out

    kit.animate(copy, drift)

    def watch(obj, t):
        out = 0.5 - 0.5 * math.cos(2 * math.pi * t)
        obj.rotation_euler.z += math.radians(18) * out
        obj.location.z += 0.015 * kit.wave(t, 2)

    kit.animate(real, watch)
    return team
