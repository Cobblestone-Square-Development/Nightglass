"""Seer: a young witch with a crystal ball, standing on the plinth with a gentle idle.

Her figure is a generated model (art/sources/seer.glb, see art/sources/README.md): Rodin Gen-2.5 from
art/turnarounds/seer-front.png, -side.png and -back.png (art/generate_models.py). Its colour picture shows as pure glow
and ignores the scene's light; here it becomes her colour, lit by the table like the other figures, with a little of
it as glow, and is halved to 1024 px for the budget.
"""

import os

import figure
import kit

TEAM = kit.VILLAGE

SOURCE = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "sources", "seer.glb")
HEIGHT = 1.38         # standing height above the plinth top, pointed hat included


def build():
    team = kit.plinth(TEAM)
    witch = figure.load(SOURCE, "Seer")
    figure.fit(witch, HEIGHT)
    figure.material(witch, "Seer", glow=0.3, unlit_source=True, shrink={"": 1024})
    figure.idle(witch)
    return team
