"""Matchmaker: a matchmaker in a caped jacket and bonnet, with a heart on a bow, standing on the plinth with a gentle idle.

The figure is a generated model (art/sources/matchmaker.glb, see art/sources/README.md): Rodin Gen-2.5 from
art/turnarounds/matchmaker-front.png, -side.png and -back.png (art/generate_models.py). Its colour picture shows as pure
glow and ignores the scene's light; here it becomes the figure's colour, lit by the table like the other figures, with
a little of it as glow, and is halved to 1024 px for the budget.
"""

import os

import figure
import kit

TEAM = kit.VILLAGE

SOURCE = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "sources", "matchmaker.glb")
HEIGHT = 1.3          # standing height above the plinth top


def build():
    team = kit.plinth(TEAM)
    body = figure.load(SOURCE, "Matchmaker")
    figure.fit(body, HEIGHT)
    figure.material(body, "Matchmaker", glow=0.3, unlit_source=True, shrink={"": 1024})
    figure.idle(body)
    return team
