"""The last step of every character's script: pictures to judge it by, flat views to lay over a drawing, and the game's file."""
import json
import os
import sys

import numpy as np

import kit
from . import game, view

VIEWS = {"front": 0, "three": 35, "side": 90, "back": 180}


def args():
    """<out.glb or ->  [picture.png, folder/ or -]  [all | head]"""
    a = kit.args()
    return a[0], a[1] if len(a) > 1 and a[1] != "-" else None, a[2] if len(a) > 2 else "all"


def finish(P, out, picture=None, what="all"):
    print("triangles", sum(len(f) - 2 for p in P.parts for f in p.faces), {p.name: len(p.faces) for p in P.parts})
    if picture:
        for p in P.parts:
            view.put(p)
        (flat if picture.endswith(("/", "\\")) else look)(P, picture, what)
    if out != "-":
        kit.reset()
        game.export(P, out)


def look(P, picture, what):
    tmp = picture + ".tmp.png"
    shot = lambda *v, **k: view.shot(tmp, *v, **k)
    big, top = P.size, P.at + [0, 0, 0.118 * P.size]
    if what == "head":
        rows = [[shot(top, 1.06 * big, y, 0.0) for y in (0, 35, 65, 90)], [shot(top, 1.06 * big, y, z) for y, z in ((180, 0), (140, .1), (20, .7), (-40, 0))]]
    else:
        tall = P.at[2] + 0.26 * big
        rows = [[shot((0, 0, tall / 2), 3.25 * tall, y, 0, size=(700, 1100)) for y in (0, 35, 90, 180)],
                [shot(top, 1.4 * big, y, 0, size=(700, 700)) for y in (0, 35)] + [shot(P.fist, .8, -40, 0, size=(700, 700)), shot((.1, 0, .15), 1.5, 40, .2, size=(700, 700))]]
    view.sheet(picture, rows)
    os.remove(tmp)


def flat(P, folder, what):
    """Views without perspective on a clear ground, for sheet.py to lay over a drawing. views.json says how many pixels make a metre and where the ground and the middle are."""
    os.makedirs(folder, exist_ok=True)
    low = P.at[2] if what == "head" else 0.0
    high = max(p.verts[:, 2].max() for p in P.parts) + 0.02
    side = 1200
    scale = side / ((high - low) * 1.04)
    for name, yaw in VIEWS.items():
        view.plan(folder + what + "-" + name + ".png", yaw, low - (high - low) * 0.02, high + (high - low) * 0.02, side)
    json.dump({"pixels_per_metre": scale, "k": P.k}, open(folder + "views.json", "w"))
