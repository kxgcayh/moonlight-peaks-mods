"""Builds the High Ponytail hairstyle from the Hairstyle Loader kit's template.

Usage (from the mods folder):
  blender --background HairstyleLoader/kit/hairstyle_pack/template.blend --python-exit-code 1 \
      --python HighPonytailHair/blender/build_hair.py -- [--icon <folder>]

Writes blender/high-ponytail.blend and pack/ (hair.mesh, pack.json); hand edits in that .blend are lost.
With --icon it only renders the passes HairPackTools/paint_icon.py turns into icon.png, using a
shorter tail so the whole style fits.
Blender axes: Z up, the face looks toward -Y.
"""
import math
import os
import random
import sys

MOD = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(os.path.dirname(MOD), "HairPackTools"))
from hair_shapes import CENTER, ICON, S, V, begin, finish, lock, pulled_shell, sideburn, tie  # noqa: E402

COLORS = [("Black", "#1E1A1C"), ("Dark Brown", "#4A2F22"), ("Chestnut", "#7A4A2C"), ("Auburn", "#8C3A22"),
          ("Blonde", "#D2AE6E"), ("Silver", "#C4C4CC"), ("Midnight Blue", "#0E285E"), ("Violet", "#3B1C51"),
          ("Rose", "#A8506E")]

rng = random.Random(7)


def high_ponytail():
    G = S(180, 58, .045)
    D = (G - CENTER).normalized()
    pulled_shell("Pulled hair", {0: 1.232, 25: 1.222, 45: 1.180, 60: 1.120, 72: 1.082, 86: 1.066, 99: 1.056, 107: 1.018, 113: .955, 121: .895,
                                 134: .862, 152: .850, 180: .848}, G)
    for side, word in ((1, "right"), (-1, "left")):
        sideburn(side, f"Sideburn {word}")
    tie("Tie", G - D * .012, G + D * .070, .066)
    K = G + D * .045
    for i in range(12):
        a = 2 * math.pi * i / 12
        x, y = math.cos(a), math.sin(a)
        end = .36 + .08 * rng.random() + .05 * abs(x)
        low = .34 if ICON else 0  # shorter tail in the icon
        lock(f"Tail {i + 1}", [K + V(x * .030, y * .020, 0), K + V(x * .062, .070 + y * .040, .058 + .012 * y),
                               V(x * .125, .440 + y * .055, 1.16), V(x * .160, .455 + y * .060, .90 + low * .4),
                               V(x * .145, .400 + y * .052, .64 + low * .8), V(x * .075 + .04 * math.sin(i), .350 + y * .045, end + low)],
             .074, .048, root=.42, belly=.55, wave=.016, freq=3, phase=i, c0=.05, c1=1.1,
             tint=.22 * (i % 2) - .08, n=54, up=V(x * .6, y + .35, .15))
    for k, (a0, a1, e1, w) in enumerate([(-2, -10, 13, .056), (12, 8, 17, .048), (22, 26, 11, .054), (-20, -30, 9, .054),
                                         (34, 44, 6, .048), (-32, -46, 5, .046)]):
        lock(f"Fringe {k + 1}", [S(a0 * .5, 74, -.020), S((a0 + a1) / 2, 46, .034 + .006 * (k % 2)), S(a1, e1, .034)], w,
             root=.25, c1=.55, belly=.5, tint=.14 * (k % 2))
    for s, side in ((1, "right"), (-1, "left")):
        lock(f"Side lock {side}", [S(s * 28, 66, -.020), S(s * 42, 46, .026), V(s * .302, -.182, 1.070), V(s * .340, -.168, .965),
                                   V(s * .342, -.172, .860), V(s * .318, -.198, .770), V(s * .285, -.222, .690)], .058, .024,
             root=.12, c1=1, belly=.5, n=48)


begin("High Ponytail", root=(.07, .035, .06), tip=(.55, .06, .12))
high_ponytail()
finish(MOD, "high-ponytail.blend", "74f75895-b084-4879-89d9-7e2a58864083", COLORS,
       rig=dict(sway=True, swayAmount=1, frontLocks=.4))
