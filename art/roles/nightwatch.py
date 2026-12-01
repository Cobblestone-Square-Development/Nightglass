"""Night Watch: a lantern hanging from a post, swinging gently, its flame flickering."""

import math

import kit

TEAM = kit.VILLAGE


def build(team):
    """Build the model on the plinth; `team` is the team-colour material."""
    wood = kit.mat("Post", "#5a3e2b", rough=0.85)
    iron = kit.mat("Iron", "#3d3a45", rough=0.45, metal=0.8)
    glass = kit.mat("LanternGlass", "#ffe2b0", rough=0.1, emit=TEAM, strength=0.6, alpha=0.3)
    flame = kit.mat("Flame", "#ffd27a", rough=0.4, emit="#ffb347", strength=6.0)

    kit.cyl("Pole", 0.04, 0.96, (-0.2, 0.05, 0.48), wood, verts=8, bevel=0.006)
    kit.box("Arm", (0.4, 0.045, 0.045), (-0.01, 0.05, 0.92), wood, bevel=0.006)
    kit.box("Brace", (0.2, 0.03, 0.03), (-0.12, 0.05, 0.83), wood, rot=(0, math.radians(45), 0))
    kit.cyl("PoleBase", 0.09, 0.05, (-0.2, 0.05, 0.025), wood, verts=8)

    lantern = kit.pivot("Lantern", (0.1, 0.05, 0.9))
    lantern.scale = (1.6, 1.6, 1.6)
    kit.torus("Ring", 0.035, 0.007, (0, 0, -0.04), iron, rot=(math.radians(90), 0, 0), segs=12, ring=4,
              parent=lantern)
    kit.cone("Roof", 0.11, 0.025, 0.08, (0, 0, -0.11), iron, verts=6, parent=lantern)
    kit.cyl("TopPlate", 0.09, 0.02, (0, 0, -0.155), iron, verts=6, parent=lantern)
    kit.cyl("Glass", 0.08, 0.2, (0, 0, -0.26), glass, verts=6, parent=lantern)
    for i in range(6):
        a = math.radians(60 * i)
        kit.box(f"Bar{i}", (0.012, 0.012, 0.2), (0.082 * math.cos(a), 0.082 * math.sin(a), -0.26), iron,
                parent=lantern)
    kit.cyl("Base", 0.095, 0.025, (0, 0, -0.37), iron, verts=6, parent=lantern)
    fire = kit.ico("Flame", 0.035, (0, 0, -0.27), flame, subdiv=2, scale=(1, 1, 1.7), parent=lantern)
    fire.data.shade_smooth()

    def swing(obj, t):
        obj.rotation_euler.x += math.radians(6) * kit.wave(t, 1)
        obj.rotation_euler.y += math.radians(4) * kit.wave(t, 1, 0.25)

    kit.animate(lantern, swing)

    def flicker(obj, t):
        k = 0.5 * kit.wave(t, 5) + 0.3 * kit.wave(t, 9, 0.3) + 0.2 * kit.wave(t, 14, 0.7)
        obj.scale = (1 - 0.1 * k, 1 - 0.1 * k, 1.7 + 0.35 * k)

    kit.animate(fire, flicker, step=1)
