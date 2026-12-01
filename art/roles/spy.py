"""Spy: a hooded figure holding a wolf mask on a stick. The mask rises to hide the face, then lowers again."""

import math

import kit

TEAM = kit.VILLAGE


def build(team):
    """Build the model on the plinth; `team` is the team-colour material."""
    cloak = kit.mat("Cloak", "#2b3045", rough=0.85)
    shadow = kit.mat("Shadow", "#08090f", rough=0.9)
    eyes = kit.mat("Eyes", "#ffd28a", rough=0.3, emit="#ffb347", strength=3.0)
    fur = kit.mat("WolfMask", "#8d8f9c", rough=0.7)
    wood = kit.mat("Stick", "#7a5636", rough=0.8)
    red = kit.mat("MaskEyes", "#d9475a", rough=0.4, emit="#d9475a", strength=2.0)

    kit.cone("Body", 0.3, 0.12, 0.6, (0, 0, 0.3), cloak, verts=10, bevel=0.01)
    kit.torus("Clasp", 0.13, 0.02, (0, 0, 0.58), team, segs=16, ring=4)

    head = kit.pivot("Head", (0, 0, 0.72))
    kit.ico("Hood", 0.2, (0, 0, 0), cloak, subdiv=2, scale=(1, 1, 1.15), parent=head)
    kit.cone("HoodPeak", 0.12, 0.0, 0.18, (0, 0.04, 0.24), cloak, verts=8, rot=(math.radians(-15), 0, 0), parent=head)
    kit.ico("Face", 0.15, (0, -0.07, -0.01), shadow, subdiv=2, scale=(1, 0.8, 1.05), parent=head)
    for s in (-1, 1):
        kit.ico(f"Eye{s}", 0.022, (0.055 * s, -0.18, 0.01), eyes, subdiv=1, scale=(1.3, 0.6, 0.7), parent=head)

    # The mask on its stick, held in the right hand.
    hand = kit.pivot("Hand", (0.24, -0.2, 0.3))
    kit.ico("Glove", 0.05, (0, 0, 0), cloak, subdiv=1, parent=hand)
    kit.cyl("Stick", 0.012, 0.42, (0, 0, 0.2), wood, verts=6, parent=hand)
    mask = kit.pivot("Mask", (-0.04, -0.03, 0.42), parent=hand)
    kit.ico("Muzzle", 0.12, (0, 0, 0), fur, subdiv=1, scale=(1, 0.55, 0.9), parent=mask)
    kit.cone("Snout", 0.06, 0.02, 0.12, (0, -0.1, -0.03), fur, verts=6, rot=(math.radians(90), 0, 0), parent=mask)
    for s in (-1, 1):
        kit.cone(f"Ear{s}", 0.045, 0.0, 0.1, (0.07 * s, 0, 0.11), fur, verts=4, parent=mask)
        kit.ico(f"MaskEye{s}", 0.016, (0.045 * s, -0.065, 0.03), red, subdiv=1, parent=mask)

    def raise_mask(obj, t):
        # Lowered at the edges of the loop; raised and moved in front of the face in the middle.
        u = kit.ease(t)
        u = min(1.0, u * 1.4)
        obj.location.x += -0.2 * u
        obj.location.z += 0.02 * u

    kit.animate(hand, raise_mask, step=1)

    def tilt(obj, t):
        obj.rotation_euler.z += math.radians(10) * kit.wave(t, 1, 0.25)

    kit.animate(head, tilt)
