"""Villager (second look): a bearded villager in a brimmed hat, waistcoat and work coat, standing on the plinth
with a gentle idle. Players get this look or the first (roles/villager.py) by seat (RoleModels.cs).

His figure is a generated model (art/sources/villager-guy.glb, see art/sources/README.md): Rodin Gen-2.5 from
art/turnarounds/villager-2-front.png, -side.png and -back.png, about 9,700 triangles. Like the girl's, its colour picture shows
as pure glow; here it becomes his colour, lit by the table, and is halved to 1024 px for the budget.
"""

import os

import figure
import kit

TEAM = kit.VILLAGE

SOURCE = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "sources", "villager-guy.glb")
HEIGHT = 1.3


def build():
    team = kit.plinth(TEAM)
    guy = figure.load(SOURCE, "Villager")
    figure.fit(guy, HEIGHT)
    figure.material(guy, "Villager", glow=0.3, unlit_source=True, shrink={"": 1024})
    figure.idle(guy, turn=7, lean=1.0)
    return team
