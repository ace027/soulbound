"""The base every sculpted person starts from, made from numbers alone: a young man in plain clothes.

blender -b -P sculpted.py -- <out.glb or ->  [picture.png, or a folder/ for flat views]  [all | head]
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import kit
from sculpt import person, stage, styles

kit.reset()
out, picture, what = stage.args()
P = person.Person("human", head_size=1.09)
P.face()
P.on_head(styles.tousled(P.head))
if what == "all":
    P.neck()
    P.hands()
    P.plain()
stage.finish(P, out, picture, what)
