"""Villager (second look): a bearded villager in a brimmed hat, waistcoat and work coat, standing on the plinth
with a gentle idle. Players get this look or the first (roles/villager.py) by seat (RoleModels.cs).

His figure is a generated model (art/sources/villager-guy.glb, see art/sources/README.md): cut to 25,000
triangles from 500,000, with 2048 px colour, bump and shine pictures. The bump and shine pictures are halved
here to keep the file near the budget; the colour stays full size.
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
    figure.material(guy, "Villager", glow=0.3, shrink={"normal": 1024, "metallic": 1024})
    figure.idle(guy, turn=7, lean=1.0)
    return team
