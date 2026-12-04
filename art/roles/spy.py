"""Spy: a spy in a long coat with a fur collar, a scarf over the mouth, standing on the plinth with a gentle idle.

The figure is a generated model (art/sources/spy.glb, see art/sources/README.md): Rodin Gen-2.5 from
art/turnarounds/spy-front.png, -side.png and -back.png (art/generate_models.py). Its colour picture shows as pure
glow and ignores the scene's light; here it becomes the figure's colour, lit by the table like the other figures, with
a little of it as glow, and is halved to 1024 px for the budget.
"""

import os

import figure
import kit

TEAM = kit.VILLAGE

SOURCE = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "sources", "spy.glb")
HEIGHT = 1.32          # standing height above the plinth top


def build():
    team = kit.plinth(TEAM)
    body = figure.load(SOURCE, "Spy")
    figure.fit(body, HEIGHT)
    figure.material(body, "Spy", glow=0.3, unlit_source=True, shrink={"": 1024})
    figure.idle(body)
    return team
