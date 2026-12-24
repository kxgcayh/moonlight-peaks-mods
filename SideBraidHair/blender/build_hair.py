"""Builds the Side Braid hairstyle from the Hairstyle Loader kit's template.

Usage (from the mods folder):
  blender --background HairstyleLoader/kit/hairstyle_pack/template.blend --python-exit-code 1 \
      --python SideBraidHair/blender/build_hair.py -- [--icon <folder>]

Writes blender/side-braid.blend and pack/ (hair.mesh, pack.json); hand edits in that .blend are lost.
With --icon it only renders the passes HairPackTools/paint_icon.py turns into icon.png, using a
shorter braid so the whole style fits. The braid is modelled on the character's right and mirrored to
the left for the game; the icon keeps it on the right, where the game's icon angle can show it.
Blender axes: Z up, the face looks toward -Y.
"""
import math
import os
import sys

MOD = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(os.path.dirname(MOD), "HairPackTools"))
from hair_shapes import (ICON, S, V, at, begin, finish, frame, lock, part, scalp, sideburn,  # noqa: E402
                         spline, swept_shell, tie)

COLORS = [("Black", "#1E1A1C"), ("Dark Brown", "#4A2F22"), ("Chestnut", "#7A4A2C"), ("Auburn", "#8C3A22"),
          ("Blonde", "#D2AE6E"), ("Silver", "#C4C4CC"), ("Midnight Blue", "#0E285E"), ("Violet", "#3B1C51"),
          ("Rose", "#A8506E")]


def side_braid():
    scalp({0: 46, 30: 44, 55: 36, 72: 24, 90: 18, 112: 6, 135: -18, 180: -28})
    G = V(-.245, .225, 1.020) if ICON else V(-.150, .275, .795)
    back = 1.0 if ICON else 0   # the icon's braid starts higher
    curves = [
        [part(50), S(46, 38, .02), at(66, 1.105), at(84, 1.066), at(100, 1.056), at(112, .965), at(125, .878), at(158, .838), G],
        [part(60), S(62, 46, .03), at(82, 1.135), at(100, 1.110), at(116, 1.050), at(130, .970), at(147, .905), at(168, .868), G],
        [part(76), S(94, 60, .03), S(110, 40, .03), S(124, 24, .03), at(138, 1.060), at(150, .985), at(162, .925), at(178, .885), G],
        [part(96), S(140, 74, .03), S(152, 56, .03), S(160, 38, .03), S(167, 20, .03), at(173, 1.020), at(180, .955), at(-171, .900), G],
        [part(112), S(-176, 76, .03), S(-176, 58, .03), S(-175, 40, .03), S(-172, 22, .03), at(-169, 1.030), at(-165, .965), at(-160, .900), G],
        [part(96), S(-130, 74, .03), S(-140, 56, .03), S(-146, 38, .03), S(-150, 21, .03), at(-152, 1.025), at(-153, .960), at(-153, .895), G],
        [part(76), S(-82, 62, .03), S(-98, 44, .03), S(-112, 28, .03), at(-124, 1.080), at(-133, 1.000), at(-140, .935), at(-146, .880), G],
        [part(60), S(-52, 48, .03), at(-74, 1.150), at(-92, 1.120), at(-108, 1.065), at(-120, .990), at(-131, .925), at(-140, .870), G],
        [part(50), S(-40, 40, .02), at(-62, 1.115), at(-80, 1.072), at(-98, 1.056), at(-111, .965), at(-121, .890), at(-135, .850), G]]
    if back:   # keep the braid side from dipping below the raised braid
        for curve, z in ((curves[6], 1.03), (curves[7], 1.02), (curves[8], 1.00)):
            for k, az in ((5, -118), (6, -122), (7, -127)):
                curve[k] = at(az, z + .01 * (7 - k), .01)
    swept_shell("Swept hair", curves)
    for side, word in ((1, "right"), (-1, "left")):
        sideburn(side, f"Sideburn {word}")
    # fringe, from the part across the forehead and a shorter answer on the other side
    for k, (th, a1, e1, a2, e2, w) in enumerate([(66, -20, 50, -50, 17, .062), (60, -10, 46, -40, 14, .064),
                                                  (54, 0, 43, -20, 18, .056), (50, 8, 42, -2, 24, .044)]):
        lock(f"Fringe {k + 1}", [part(th, -.030), S(a1 * .3 + 12, e1 + 9, .024), S(a1, e1 - 4, .040 - .003 * k), S(a2, e2, .034)], w,
             root=.2, c1=.7, belly=.5, tint=.10 * (k % 2))
    lock("Fringe right", [part(56, -.030), S(30, 52, .026), S(46, 34, .038), S(58, 16, .036)], .050, root=.15, c1=.6, belly=.5)
    # loose face-framing locks
    lock("Tendril right", [part(58, -.030), S(34, 56, .020), V(.292, -.190, 1.090), V(.338, -.168, .985), V(.345, -.165, .880),
                           V(.322, -.190, .780), V(.290, -.215, .690)], .056, .023, root=.12, c1=1.05, belly=.5, n=48)
    lock("Tendril left", [S(-30, 60, -.020), S(-44, 44, .028), V(-.312, -.182, 1.040), V(-.340, -.172, .945),
                          V(-.332, -.185, .850), V(-.305, -.210, .765)], .050, .021, root=.12, c1=.95, belly=.5, n=44)
    if not ICON:
        lock("Nape wisp", [S(172, -22, .01), S(176, -36, .035), V(.015, .235, .73)], .034, c1=.8)
    # three woven strands over the shoulder
    # it rests on the shoulder and chest: the farther out and the longer it is, the more it floats when the head moves
    path = spline([G + V(.025, 0, .025), V(-.215, .215, .760), V(-.246, .090, .755), V(-.226, -.066, .716),
                   V(-.180, -.174, .630), V(-.158, -.208, .530), V(-.150, -.238, .430)], 150)
    turns, bulk = 3.3, 1
    if ICON:
        path, turns = spline([G + V(.03, 0, .01), V(-.325, .205, 1.050), V(-.385, .165, 1.005), V(-.400, .145, .915),
                              V(-.385, .135, .848)], 150), 2.0
    for s in range(3):
        pts = []
        for i, p in enumerate(path):
            t, T = i / (len(path) - 1), frame(path, i)
            N = p - V(0, .03, p.z)
            N = (N - T * N.dot(T)).normalized()
            ph, size = 2 * math.pi * (turns * t + s / 3), 1 - .32 * t
            pts.append(p + T.cross(N) * math.sin(ph) * .048 * size * bulk + N * math.sin(2 * ph) * .024 * size * bulk)
        lock(f"Braid strand {s + 1}", pts, .049 * bulk, .038 * bulk, root=.8, tip=.62, belly=.25, n=170, c0=.35, c1=.95,
             groove=.08, tint=.07 * (s - 1), m=14)
    e = path[-1]
    tie("Tie", e + V(0, 0, .024 * bulk), e + V(0, 0, -.022 * bulk), .036 * bulk)
    for k, (dx, dy, w) in enumerate([(-.046, 0, .032), (0, -.028, .036), (.044, 0, .032), (0, .028, .032)]):
        lock(f"Braid end {k + 1}", [e + V(dx * .2, dy * .2, -.005), e + V(dx * bulk, dy * bulk, -.07), e + V(dx * .5 * bulk, dy * bulk, -.150)], w * bulk,
             c0=.92, c1=1.1, belly=.45, up=V(0, -1, 0), n=20)


begin("Side Braid", root=(.13, .055, .17), tip=(.58, .22, .40))
side_braid()
finish(MOD, "side-braid.blend", "527b0700-dc5e-4cc5-9c1f-ebc06830e84d", COLORS,
       rig=dict(sway=True, swayAmount=.4, frontLocks=.3), mirrored=True)
