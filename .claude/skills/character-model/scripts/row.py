"""Puts pictures side by side on a light background.

blender -b -P row.py -- <out.png> <height> <a.png> [<b.png> ...]
"""
import sys

import bpy
import numpy as np

out, tall, *files = sys.argv[sys.argv.index("--") + 1:]
row = []
for f in files:
    im = bpy.data.images.load(f)
    im.scale(round(im.size[0] * int(tall) / im.size[1]), int(tall))
    w, h = im.size
    x = np.array(im.pixels[:], dtype=np.float32).reshape(h, w, 4)
    x[..., :3] = x[..., :3] * x[..., 3:] + np.array([0.80, 0.84, 0.88]) * (1 - x[..., 3:])
    x[..., 3] = 1
    row.append(x)
sheet = np.concatenate(row, 1)
im = bpy.data.images.new("row", sheet.shape[1], sheet.shape[0])
im.pixels = sheet.ravel()
im.filepath_raw, im.file_format = out, "PNG"
im.save()
