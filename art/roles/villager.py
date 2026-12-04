"""Villager (first look): a village girl in a headscarf, apron and pinafore, standing on the plinth with a gentle
idle. The Villager has two looks; players get one or the other by seat (RoleModels.cs). The second is
roles/villager-2.py.

Her figure is a generated model (art/sources/villager-girl.glb, see art/sources/README.md): Rodin Gen-2.5 from
art/turnarounds/villager-front.png, -side.png and -back.png, about 9,700 triangles. Its colour picture shows as pure glow and
ignores the scene's light; here it becomes her colour, lit by the table like the other figures, with a little of it
as glow, and is halved to 1024 px for the budget.
"""

import os

import figure
import kit

TEAM = kit.VILLAGE

SOURCE = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "sources", "villager-girl.glb")
HEIGHT = 1.3          # standing height above the plinth top (a little shorter than the Seer's witch)


def build():
    team = kit.plinth(TEAM)
    girl = figure.load(SOURCE, "Villager")
    figure.fit(girl, HEIGHT)
    figure.material(girl, "Villager", glow=0.3, unlit_source=True, shrink={"": 1024})
    figure.idle(girl)
    return team
