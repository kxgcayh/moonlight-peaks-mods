"""Rebuilds the sides, back and front locks of the Wolf Cut as smooth layers around the ears.

Usage (from the mods folder):
  blender --background WolfCutHair/blender/wolf-cut.blend --python-exit-code 1 \
      --python WolfCutHair/blender/rebuild_sides.py -- [--icon <folder>]

The crown and fringe stay as modelled; the pieces named in REPLACED and the ones this script made are
rebuilt, so it can run again. Without --icon it saves the .blend. With --icon it saves nothing and
renders the passes for HairPackTools/paint_icon.py. Z is up, the face looks toward -Y.
"""
import math
import os
import random
import re
import sys

import bmesh
import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
ICON = sys.argv[sys.argv.index("--icon") + 1] if "--icon" in sys.argv else None
HAIR = bpy.data.collections["Loose wolf cut"]
MADE = re.compile(r"Side layer|Middle back layer|Long back layer|Front lock (left|right)|Cap lock \d+|Tail lock \d+|Nape wisp (left|right)"
                  r"|(Cheek|Jaw|Long face) lock (left|right)|Loose strand \d+")
REPLACED = re.compile(r"(Left|Right) (cheek layer|temple layer|ear flick|nape flick|front wisp|long front lock|loose back layer \d)"
                      r"|Rear shag.*|Loose back underlayer|Nape shell|Under-crown (left|right) .*")
# the original ink blue to teal, by position along a lock
GRADIENT = [(0, (.021, .036, .076)), (.45, (.022, .045, .112)), (.75, (.030, .100, .205)), (1, (.042, .215, .270))]
CENTER = Vector((0, 0, 1.02))

for o in list(HAIR.objects):
    if MADE.fullmatch(o.name) or REPLACED.fullmatch(o.name):
        bpy.data.objects.remove(o)
MAT = next(o for o in HAIR.objects if o.name == "Long swept fringe").data.materials[0]
head = bpy.data.objects["Player head (reference)"]


def V(*a):
    return Vector(a)


def tree(flat_ears):
    points = []
    for v in head.data.vertices:
        p = head.matrix_world @ v.co
        if flat_ears and ((p.y - .035) / .085) ** 2 + ((p.z - .955) / .110) ** 2 < 1:
            p.x = math.copysign(min(abs(p.x), .279), p.x)
        points.append(p)
    return BVHTree.FromPolygons(points, [tuple(p.vertices) for p in head.data.polygons])


SKULL = tree(True)


def ease(a, b, x):
    t = max(0, min(1, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


def direction(az, el):
    a, e = math.radians(az), math.radians(el)
    return V(math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e))


def skull(d):
    hit = SKULL.ray_cast(CENTER + d * 2, -d)[0]
    return (hit - CENTER).length


def color(t):
    for (a, ca), (b, cb) in zip(GRADIENT, GRADIENT[1:]):
        if t <= b:
            return Vector(ca).lerp(Vector(cb), (t - a) / (b - a))
    return Vector(GRADIENT[-1][1])


def table(keys, x):
    for (a, va), (b, vb) in zip(keys, keys[1:]):
        if x <= b:
            return va + (vb - va) * ease(a, b, x)
    return keys[-1][1]


def spline(points, n):
    q = [2 * points[0] - points[1]] + list(points) + [2 * points[-1] - points[-2]]
    out = []
    for i in range(n):
        t = i / (n - 1) * (len(points) - 1)
        k = min(int(t), len(points) - 2)
        u = t - k
        a, b, c, d = q[k:k + 4]
        out.append(.5 * (2 * b + (c - a) * u + (2 * a - 5 * b + 4 * c - d) * u * u + (3 * b - a - 3 * c + d) * u ** 3))
    return out


def set_paint(me, strand, info):
    for key, values in (("Strand", [v * .5 + V(.5, .5, .5) for v in strand]), ("Info", info)):
        attr = me.color_attributes.new(key, "FLOAT_COLOR", "POINT")
        for i, c in enumerate(values):
            attr.data[i].color = (*c, 1)


def add_mesh(name, verts, faces, colors, strand, info):
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, [], faces)
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    attr = me.color_attributes.new("Hair Gradient", "FLOAT_COLOR", "POINT")
    for i, c in enumerate(colors):
        attr.data[i].color = (*(max(0, min(1, x)) for x in c), 1)
    me.color_attributes.active_color = attr
    if ICON:
        set_paint(me, strand, info)
    for p in me.polygons:
        p.use_smooth = True
    me.materials.append(MAT)
    o = bpy.data.objects.new(name, me)
    HAIR.objects.link(o)


def curtain(name, reach, top, ends, count, tip, lift, taper, flick, ear=0, sweep=0, tint=1, seed=1, cols=190, rows=32, thick=.020):
    """A smooth layer hanging around the head from az -reach over the back to +reach, ending in points.

    top: elevation it starts at. ends: {angle from the face: height of the tips}. tip: how deep the
    notches between points are. lift: distance from the head. taper: pull-in at the neck."""
    rng = random.Random(seed)
    widths = [rng.uniform(.65, 1.45) for _ in range(count)]
    starts = [sum(widths[:i]) / sum(widths) for i in range(count + 1)]
    longer = [rng.uniform(-1, 1) for _ in range(count)]
    apex = [rng.uniform(.30, .70) for _ in range(count)]
    outer, inner, shades, flow, info = [], [], [], [], []
    for j in range(cols + 1):
        u = j / cols
        az = reach + u * (360 - 2 * reach)
        a = az if az <= 180 else 360 - az
        number = max(i for i in range(count) if starts[i] <= u + 1e-9)
        phase = min(1, (u - starts[number]) / (starts[number + 1] - starts[number]))
        point = phase / apex[number] if phase < apex[number] else (1 - phase) / (1 - apex[number])
        point = point ** .8
        z_end = table(ends, a) + tip * (1 - point) + .036 * longer[number]
        ridge = max(0, math.sin(math.pi * phase)) ** .55
        side = min(u, 1 - u)
        flat = direction(az, 0)
        r0 = skull(flat)
        path = []
        for i in range(25):   # over the skull
            el = top * (1 - i / 24)
            d = direction(az, el)
            path.append((CENTER + d * skull(d), d, CENTER.z + d.z * skull(d)))
        for i in range(1, 25):   # then straight down
            z = CENTER.z + (z_end - CENTER.z) * i / 24
            path.append((V(0, 0, z) + flat * r0, flat, z))
        # even spacing along the lock
        dist = [0]
        for (p, _, _), (q, _, _) in zip(path, path[1:]):
            dist.append(dist[-1] + (q - p).length)
        col, col_in, sh, fl, inf = [], [], [], [], []
        k = 0
        for i in range(rows + 1):
            t = i / rows
            want = t * dist[-1]
            while k < len(dist) - 2 and dist[k + 1] < want:
                k += 1
            w = (want - dist[k]) / max(dist[k + 1] - dist[k], 1e-6)
            p, d, z = path[k][0].lerp(path[k + 1][0], w), path[k][1].lerp(path[k + 1][1], w).normalized(), path[k][2] + (path[k + 1][2] - path[k][2]) * w
            groove = ease(.12, .5, t)
            off = lift * ease(0, .22, t) + .004 + .020 * (ridge - .6) * groove
            off -= taper * (1 - ease(z_end + .02, 1.0, z)) * (1 - ease(.86, 1, t)) if z < 1.0 else 0
            off += flick * ease(.74, 1, t) ** 1.5
            off += ear * math.exp(-((a - 97) / 24) ** 2) * math.exp(-((z - .955) / .13) ** 2)
            off -= .016 * (1 - ease(0, .035, side))
            turn = math.radians(sweep * ease(.1, 1, t) ** 1.2 * math.sin(math.radians(min(180, max(0, (a - 40) * 1.28)))) * (1 if az < 180 else -1))
            spin = lambda v: V(v.x * math.cos(turn) - v.y * math.sin(turn), v.x * math.sin(turn) + v.y * math.cos(turn), v.z)
            p, d = spin(p), spin(d)
            off += .016 * longer[number] * ease(.45, 1, t)   # some locks lie over their neighbours
            body = thick * (1 - .85 * ease(.72, 1, t)) * ease(0, .04, side + .008)
            col.append(p + d * off)
            col_in.append(p + d * (off - max(body, .002)))
            sh.append(color(t * tint) * (1 + (.16 * math.sin(number * 2.4) + .26 * (ridge - .6)) * groove))
            inf.append((t, .5 + .5 * (1 - ridge) * groove, 0))
        for i in range(rows + 1):
            fl.append((col[min(i + 1, rows)] - col[max(i - 1, 0)]).normalized())
        outer.append(col), inner.append(col_in), shades.append(sh), flow.append(fl), info.append(inf)
    n, m = cols + 1, rows + 1
    verts = [p for c in outer for p in c] + [p for c in inner for p in c]
    o = lambda j, i: j * m + i
    q = lambda j, i: n * m + j * m + i
    faces = []
    for j in range(cols):
        for i in range(rows):
            faces.append((o(j, i), o(j + 1, i), o(j + 1, i + 1), o(j, i + 1)))
            faces.append((q(j, i), q(j, i + 1), q(j + 1, i + 1), q(j + 1, i)))
        faces.append((o(j, rows), o(j + 1, rows), q(j + 1, rows), q(j, rows)))
        faces.append((o(j, 0), q(j, 0), q(j + 1, 0), o(j + 1, 0)))
    for i in range(rows):
        faces.append((o(0, i), o(0, i + 1), q(0, i + 1), q(0, i)))
        faces.append((o(cols, i), q(cols, i), q(cols, i + 1), o(cols, i + 1)))
    dark = [c * .7 for s in shades for c in s]
    add_mesh(name, verts, faces, [c for s in shades for c in s] + dark, [x for f in flow for x in f] * 2, [x for f in info for x in f] * 2)


def lock(name, points, w, th, root=.12, tip=.03, belly=.5, start=.2, end=1, n=36, m=14, groove=.10):
    pts = spline(points, n)
    verts, colors, faces, strand, info = [], [], [], [], []
    for i, p in enumerate(pts):
        t = i / (n - 1)
        T = (pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)]).normalized()
        N = p - V(0, .02, min(p.z, 1.02))
        N = (N - T * N.dot(T)).normalized()
        B = T.cross(N)
        size = root + (1 - root) * math.sin(t / belly * math.pi / 2) if t < belly else tip + (1 - tip) * max(0, 1 - ((t - belly) / (1 - belly)) ** 2.1)
        for j in range(m):
            a = 2 * math.pi * j / m
            ridge = math.cos(5 * a + .6)
            g = size * (1 + groove * ridge)
            verts.append(p + B * (math.cos(a) * w * g) + N * (math.sin(a) * th * g))
            colors.append(color(start + (end - start) * t) * (1 + .12 * ridge))
            strand.append(T)
            info.append((t, .5 + .5 * math.cos(a), 0))
    for i in range(n - 1):
        for j in range(m):
            k = (j + 1) % m
            faces.append((i * m + j, (i + 1) * m + j, (i + 1) * m + k, i * m + k))
    faces += [tuple(range(m)), tuple((n - 1) * m + j for j in range(m))]
    add_mesh(name, verts, faces, colors, strand, info)


def over(az, z, off):
    """A point `off` outside the head at an angle from the face and a height; below the ears it hangs straight."""
    if z <= CENTER.z:
        d = direction(az, 0)
        return V(0, 0, z) + V(d.x, d.y, 0) * (skull(d) + off)
    lo, hi = 0, 90
    for _ in range(24):
        el = (lo + hi) / 2
        d = direction(az, el)
        lo, hi = (el, hi) if CENTER.z + d.z * skull(d) < z else (lo, el)
    return CENTER + d * (skull(d) + off)


# 1. a full, rounded cap that curves in at cheek height
curtain("Side layer", 50, 62, [(50, 1.010), (66, .905), (95, .820), (125, .825), (155, .850), (180, .860)], 13, .085, .066, .030, -.012,
        ear=.034, sweep=9, tint=.62, seed=12)
# 2. choppy locks of uneven length over it: angle, top, tip height, bend in degrees, width
for i, (az, top, z, bend, w) in enumerate([
        (84, 1.19, .860, 9, .052), (112, 1.22, .800, -8, .058), (139, 1.20, .905, 10, .052), (163, 1.23, .775, 9, .060),
        (188, 1.19, .890, -10, .050), (213, 1.22, .790, 8, .060), (240, 1.20, .920, -9, .050), (262, 1.21, .815, 8, .056),
        (281, 1.18, .850, -7, .050)]):
    lock(f"Cap lock {i + 1}", [over(az, top + .09, .066), over(az + bend * .1, top - .03, .082), over(az + bend * .5, (top + z) / 2 - .02, .092),
                               over(az + bend * 1.1, z + .07, .088), over(az + bend * 1.9, z, .070)], w, .022, root=.45, belly=.55, start=.04, end=.70)
# 3. a thin, wispy tail: narrow at the neck, then past the shoulders. Across the back, tip height, bend, outward flick, width
for i, (u, z, bend, flick, w) in enumerate([
        (-1.0, .535, -.055, .020, .046), (-.62, .450, .030, .035, .054), (-.22, .500, -.035, .015, .056), (.16, .415, .025, .040, .056),
        (.55, .510, .045, .020, .054), (.98, .465, .045, .035, .046), (-.42, .575, -.045, .066, .042), (.36, .590, .050, .070, .042),
        (-.03, .560, -.030, .078, .040)]):
    y = .045 * u * u
    lock(f"Tail lock {i + 1}", [V(u * .235, .285 - y * 2, .985), V(u * .205, .262 - y * 1.6, .870), V(u * .165, .205 - y, .770), V(u * .185, .180 - y * .4, .670),
                                V(u * .215 + bend * .5, .185 + flick * .4, (.670 + z) / 2), V(u * .235 + bend, .200 + flick, z)], w, .022, root=.7, belly=.45, start=.40)
# 4. face-framing locks of three lengths, starting under the fringe
for s, side in ((-1, "left"), (1, "right")):
    lock(f"Cheek lock {side}", [V(s * .190, -.175, 1.225), V(s * .275, -.225, 1.130), V(s * .322, -.225, 1.020), V(s * .325, -.220, .925),
                                V(s * .285, -.240, .845)], .050, .021, root=.6, start=.10, end=.70)
    lock(f"Jaw lock {side}", [V(s * .215, -.130, 1.215), V(s * .315, -.165, 1.090), V(s * .358, -.155, .965), V(s * .350, -.150, .850),
                              V(s * .300, -.180, .750 if s < 0 else .765)], .056, .023, start=.12, end=.88)
    lock(f"Long face lock {side}", [V(s * .240, -.075, 1.190), V(s * .345, -.095, 1.050), V(s * .378, -.075, .920), V(s * .350, -.080, .790),
                                    V(s * .318, -.120, .690), V(s * .345, -.165, .600 if s < 0 else .625)], .042, .019, start=.15)
    lock(f"Nape wisp {side}", [V(s * .285, .130, .960), V(s * .285, .125, .850), V(s * .245, .100, .760), V(s * .255, .050, .690),
                               V(s * .310, .020, .650)], .036, .017, start=.45)
# 5. a few loose strands on the crown
for i, (az, bend, reach, w) in enumerate([(-62, -16, .150, .017), (38, 14, .140, .016), (118, 18, .160, .018), (-128, -14, .165, .018), (172, 16, .150, .017)]):
    if ICON and az < 0:
        continue   # reads as a scratch at icon size
    path = [(74, .075), (60, .110), (46, .125), (34, reach)]
    lock(f"Loose strand {i + 1}", [CENTER + direction(az + bend * k / 3, el) * (skull(direction(az, el)) + off) for k, (el, off) in enumerate(path)],
         w, .011, root=.4, start=0, end=.45, n=24, m=10)
# the scalp cap's lower corners used to be hidden by the old temple pieces: tuck them under the skin
for v in bpy.data.objects["Scalp foundation"].data.vertices:
    az = abs(math.degrees(math.atan2(v.co.x, -v.co.y)))
    d = (v.co - CENTER).normalized()
    if az < 100 and v.co.z < 1.13 and (v.co - CENTER).length > skull(d) - .02:
        v.co = CENTER + d * (skull(d) - .03)

if ICON:
    for o in HAIR.objects:   # shorten hanging hair so it ends inside the tile
        for v in o.data.vertices:
            if v.co.z < .86:
                v.co.z = .86 - (.86 - v.co.z) * (.38 if v.co.y < 0 else .34)
            wide = v.co.x * .5 - v.co.y * .866   # to the right in the icon
            if wide > .30:
                pull = (wide - .30) * .55
                v.co.x -= pull * .5
                v.co.y += pull * .866
        if "Info" not in o.data.color_attributes:
            vs, n = o.data.vertices, len(o.data.vertices)
            if n == 348:   # original locks: 29 rings of 12
                rings = [sum((vs[i * 12 + j].co for j in range(12)), V(0, 0, 0)) / 12 for i in range(29)]
                T = [(rings[min(i + 1, 28)] - rings[max(i - 1, 0)]).normalized() for i in range(29)]
                set_paint(o.data, [T[i // 12] for i in range(n)], [(i // 12 / 28, .5 + .5 * math.cos(2 * math.pi * (i % 12) / 12), 0) for i in range(n)])
            else:
                set_paint(o.data, [V(0, 0, -1)] * n, [(.5, .5, 0)] * n)
    sys.path.insert(0, os.path.join(os.path.dirname(os.path.dirname(HERE)), "HairPackTools"))
    from icon_passes import render_passes
    render_passes(HAIR, ICON)
else:
    if hasattr(bpy.context.scene, "hairstyle_pack"):
        bpy.context.scene.hairstyle_pack.make_icon = False   # icon.png comes from paint_icon.py
    for screen in bpy.data.screens:   # don't save the home folder as the file browser's start folder
        for space in (s for area in screen.areas for s in area.spaces if s.type == "FILE_BROWSER" and s.params):
            space.params.directory = b"//"
    bpy.ops.wm.save_as_mainfile(filepath=sys.argv[sys.argv.index("--out") + 1] if "--out" in sys.argv else bpy.data.filepath)
    print("REBUILT", len(HAIR.objects), "pieces")
