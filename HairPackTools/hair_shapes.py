"""Shared parts for hairstyles that are built by a script: locks, smooth shells, scalp, export.

A style's build_hair.py calls begin(), adds its pieces, then calls finish(). It runs in Blender on
the Hairstyle Loader kit's template.blend. Blender axes: Z up, the face looks toward -Y.
"""
import importlib.util
import json
import math
import os
import sys

import bmesh
import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree

TOOLS = os.path.dirname(os.path.abspath(__file__))
KIT = os.path.join(os.path.dirname(TOOLS), "HairstyleLoader", "kit", "hairstyle_pack")
ICON = sys.argv[sys.argv.index("--icon") + 1] if "--icon" in sys.argv else None
GOLD = Vector((.80, .52, .16))
CENTER, RADII = Vector((0, 0, 1.02)), Vector((.35, .305, .29))


def load(name):
    spec = importlib.util.spec_from_file_location(name, os.path.join(KIT, name + ".py"))
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def begin(name, root, tip):
    """Keep the template's reference head, replace its hair. root and tip are the gradient's linear colors."""
    global ROOT, TIP, HAIR, MAT, HEAD, SKULL
    ROOT, TIP = Vector(root), Vector(tip)
    reference = next(o for o in bpy.data.objects if o.type == "MESH" and "reference" in o.name.lower())
    for o in list(bpy.data.objects):
        if o.type == "MESH" and o is not reference:
            bpy.data.objects.remove(o)
    for lines in bpy.context.scene.view_layers[0].freestyle_settings.linesets:
        if lines.linestyle is None:  # the kit's icon renderer sets its color
            lines.linestyle = bpy.data.linestyles.new("LineStyle")
    HAIR = bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(HAIR)
    MAT = bpy.data.materials.new("Hair")
    MAT.use_nodes = True
    bsdf = next(n for n in MAT.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    attr = MAT.node_tree.nodes.new("ShaderNodeVertexColor")
    attr.layer_name = "Hair Gradient"
    MAT.node_tree.links.new(attr.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = .5
    HEAD, SKULL = head_tree(reference, False), head_tree(reference, True)


def head_tree(reference, flat_ears):
    points = []
    for v in reference.data.vertices:
        p = reference.matrix_world @ v.co
        if flat_ears and ((p.y - .035) / .085) ** 2 + ((p.z - .955) / .110) ** 2 < 1:
            p.x = math.copysign(min(abs(p.x), .279), p.x)
        points.append(p)
    return BVHTree.FromPolygons(points, [tuple(p.vertices) for p in reference.data.polygons])


def V(*a):
    return Vector(a)


def direction(az, el):
    a, e = math.radians(az), math.radians(el)
    return V(math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e))


def S(az, el, o=.03):
    """Point o above the skull. az: 0 face, +90 toward +X, 180 back. el: 90 top."""
    d = direction(az, el)
    return CENTER + V(*(d[i] * (RADII[i] + o) for i in range(3)))


def part(theta, o=-.012, x=.10):
    """Point on the parting line, from the hairline (theta ~45) over the crown (90) toward the back."""
    x = x * (1 - .5 * max(0, theta - 45) / 90)
    s, t = math.sqrt(1 - (x / RADII.x) ** 2), math.radians(theta)
    return V(x, -(RADII.y + o) * math.cos(t) * s, CENTER.z + (RADII.z + o) * math.sin(t) * s)


def spline(points, n):
    p = [Vector(q) for q in points]
    q = [2 * p[0] - p[1]] + p + [2 * p[-1] - p[-2]]
    out = []
    for i in range(n):
        t = i / (n - 1) * (len(p) - 1)
        k = min(int(t), len(p) - 2)
        u = t - k
        a, b, c, d = q[k:k + 4]
        out.append(.5 * (2 * b + (c - a) * u + (2 * a - 5 * b + 4 * c - d) * u * u + (3 * b - a - 3 * c + d) * u ** 3))
    return out


def add_mesh(name, verts, faces, colors, strand=None, info=None):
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
    if ICON:  # strand direction and position, for painted highlights
        for key, values in (("Strand", strand or [V(0, 0, -1)] * len(verts)), ("Info", info or [(.5, .5, 0)] * len(verts))):
            extra = me.color_attributes.new(key, "FLOAT_COLOR", "POINT")
            for i, c in enumerate(values):
                extra.data[i].color = (*((c[k] * .5 + .5) if key == "Strand" else c[k] for k in range(3)), 1)
    for p in me.polygons:
        p.use_smooth = True
    me.materials.append(MAT)
    obj = bpy.data.objects.new(name, me)
    HAIR.objects.link(obj)
    return obj


def frame(pts, i):
    return (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()


def lock(name, points, w, th=None, root=.55, tip=.03, belly=.4, wave=0, freq=2, phase=0, c0=0, c1=1,
         groove=.11, n=34, up=None, tint=0, m=18):
    """A tapered lock with shallow grooves, its flat side facing the head."""
    th = th or w * .42
    pts = spline(points, n)
    verts, colors, faces, strand, info = [], [], [], [], []
    for i, p in enumerate(pts):
        t, T = i / (n - 1), frame(pts, i)
        N = up.copy() if up else p - V(0, .02, min(p.z, 1.02))
        N = (N - T * N.dot(T)).normalized()
        B = T.cross(N)
        if t < belly:
            size = root + (1 - root) * math.sin(t / belly * math.pi / 2)
        else:
            size = tip + (1 - tip) * max(0, 1 - ((t - belly) / (1 - belly)) ** 2.1)
        q = p + B * (wave * math.sin(freq * math.pi * t + phase) * min(1, t * 3))
        base = ROOT.lerp(TIP, max(0, min(1, c0 + (c1 - c0) * t))) * (1 + tint)
        for j in range(m):
            a = 2 * math.pi * j / m
            ridge = math.cos(5 * a + .6)
            g = 1 + groove * ridge
            verts.append(q + B * (math.cos(a) * w * size * g) + N * (math.sin(a) * th * size * g))
            colors.append(base * (1 + .10 * ridge))
            strand.append(T)
            info.append((t, .5 + .5 * math.cos(a), 0))
    for i in range(n - 1):
        for j in range(m):
            k = (j + 1) % m
            faces.append((i * m + j, (i + 1) * m + j, (i + 1) * m + k, i * m + k))
    faces += [tuple(range(m)), tuple((n - 1) * m + j for j in range(m))]
    return add_mesh(name, verts, faces, colors, strand, info)


def tie(name, a, b, r, m=24):
    T = (b - a).normalized()
    N = T.orthogonal().normalized()
    B = T.cross(N)
    prof = [(0, .80), (.12, .97), (.5, 1.05), (.88, .97), (1, .80)]
    verts = [a.lerp(b, t) + (N * math.cos(2 * math.pi * j / m) + B * math.sin(2 * math.pi * j / m)) * r * s
             for t, s in prof for j in range(m)]
    faces = [(i * m + j, i * m + (j + 1) % m, (i + 1) * m + (j + 1) % m, (i + 1) * m + j)
             for i in range(len(prof) - 1) for j in range(m)]
    faces += [tuple(range(m)), tuple((len(prof) - 1) * m + j for j in range(m))]
    return add_mesh(name, verts, faces, [GOLD] * len(verts))


def scalp(hairline, gap=.012, rows=30, cols=144):
    """Underlayer that follows the real head, so no skin shows between locks."""
    keys = sorted(hairline)

    def edge(az):
        a = abs(az)
        for x0, x1 in zip(keys, keys[1:]):
            if a <= x1:
                t = (a - x0) / (x1 - x0)
                return hairline[x0] + (hairline[x1] - hairline[x0]) * t * t * (3 - 2 * t)
        return hairline[keys[-1]]
    verts, faces = [], []
    for i in range(rows + 1):
        for j in range(cols):
            az = j * 360 / cols - 180
            lo = edge(az)
            d = direction(az, lo + (90 - lo) * i / rows)
            hit = HEAD.ray_cast(CENTER + d * 2, -d)[0] or S(az, lo, 0)
            verts.append(hit + d * (gap if i else -.01))
    for i in range(rows):
        for j in range(cols):
            k = (j + 1) % cols
            faces.append((i * cols + j, i * cols + k, (i + 1) * cols + k, (i + 1) * cols + j))
    return add_mesh("Scalp underlayer", verts, faces, [ROOT.lerp(TIP, .06)] * len(verts))


def skull(d):
    """Distance from CENTER to the head surface along d, ignoring the ears."""
    hit = SKULL.ray_cast(CENTER + d * 2, -d)[0]
    return (hit - CENTER).length if hit else .25


def at(az, z, o=0):
    """Point on the head at a world height, o above the surface."""
    a = math.radians(az)
    out = V(math.sin(a), -math.cos(a), 0)
    hit = SKULL.ray_cast(V(0, 0, z) + out * 2, -out)[0]
    return hit + out * o


def ease(a, b, x):
    t = max(0, min(1, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


def strands(x, count):
    """0 in the valleys between strands, 1 on top; strands differ in width."""
    x = x * count + .28 * math.sin(x * count * 2.1) + .2 * math.sin(x * count * .7 + 1)
    return abs(math.sin(math.pi * x)) ** .55, int(math.floor(x))


def grid_mesh(name, points, colors, flow, info, closed):
    rows, cols = len(points), len(points[0])
    faces = [(i * cols + j, i * cols + (j + 1) % cols, (i + 1) * cols + (j + 1) % cols, (i + 1) * cols + j)
             for i in range(rows - 1) for j in range(cols if closed else cols - 1)]
    flat = lambda table: [x for row in table for x in row]
    return add_mesh(name, flat(points), faces, flat(colors), flat(flow), flat(info))


def pulled_shell(name, edge, G, count=17, cols=312, rows=40):
    """One smooth surface from the hairline up to a tie. edge: {angle: height}, mirrored left and right."""
    keys = sorted(edge)
    curve = spline([V(a, edge[a], 0) for a in keys], 361)

    def height(az):
        a = abs(az)
        k = min(range(len(curve)), key=lambda i: abs(curve[i].x - a))
        return curve[k].y
    target = (G - CENTER).normalized()
    P, C, F, I = [[] for _ in range(rows + 2)], [[] for _ in range(rows + 2)], [[] for _ in range(rows + 2)], [[] for _ in range(rows + 2)]
    for j in range(cols):
        u = j / cols
        az = u * 360 - 180
        d0 = (at(az, height(az)) - CENTER).normalized()
        ridge, number = strands(u, count)
        shade = .10 * math.sin(number * 2.4)
        line = []
        for i in range(rows + 1):
            t = i / rows
            d = d0.slerp(target, t)
            r = skull(d) + .020 + .026 * ease(0, .30, t) + .017 * (ridge - .6) * ease(.05, .38, t)
            r = r + ((G - CENTER).length - r) * ease(.86, 1, t)
            line.append(CENTER + d * r)
        rim = [CENTER + d0 * (skull(d0) - .012), CENTER + d0.slerp(target, -.006) * (skull(d0) + .008)]
        for i, q in enumerate(rim + line[1:]):
            t = max(0, i - 1) / rows
            P[i].append(q)
            C[i].append(ROOT.lerp(TIP, .05 + .13 * t) * (1 + (shade + .10 * (ridge - .6)) * ease(.03, .35, t)))
            a, b = line[max(0, min(rows - 1, i - 1))], line[max(1, min(rows, i))]
            F[i].append((b - a).normalized())
            I[i].append((t, .5 + .5 * (1 - ridge) * ease(.06, .4, t), 0))
    return grid_mesh(name, P[:rows + 1], C[:rows + 1], F[:rows + 1], I[:rows + 1], True)


def swept_shell(name, curves, count=12, cols=260, rows=56, c1=.42):
    """One smooth surface through curves that run from the parting line to the braid.

    The first and last curves are its free edges, around the ears."""
    lines = [spline(c, rows + 1) for c in curves]
    across = [spline([line[i] for line in lines], cols + 1) for i in range(rows + 1)]
    P, C, F, I = [], [], [], []
    for i in range(rows + 1):
        v = i / rows
        pr, cr, fr, ir = [], [], [], []
        for j in range(-2, cols + 3):
            k = max(0, min(cols, j))
            u = k / cols
            q = across[i][k]
            d = (q - CENTER).normalized()
            side = min(u, 1 - u)
            ridge, number = strands(u, count)
            soft = ease(.01, .09, side) * ease(0, .15, v)
            lift = .018 + .034 * ease(0, .13, side)
            lift = lift * (.15 + .85 * ease(0, .20, v)) + .019 * (ridge - .6) * soft
            r = skull(d) + lift
            free = ease(.70, .97, v)
            r += (max(r, (q - CENTER).length) - r) * free
            if j < 0 or j > cols:   # roll the free edge under
                n = -j if j < 0 else j - cols
                r -= .012 * n + .010 * (n - 1)
            pr.append(CENTER + d * r)
            shade = .10 * math.sin(number * 2.4)
            cr.append(ROOT.lerp(TIP, .04 + (c1 - .04) * v) * (1 + (shade + .10 * (ridge - .6)) * soft))
            a, b = across[max(i - 1, 0)][k], across[min(i + 1, rows)][k]
            fr.append((b - a).normalized())
            ir.append((v, .5 + .5 * (1 - ridge) * soft, 0))
        P.append(pr), C.append(cr), F.append(fr), I.append(ir)
    return grid_mesh(name, P, C, F, I, False)


def sideburn(side, name):
    """Small flat point in front of the ear."""
    lock(name, [at(side * 66, 1.125, .010), at(side * 70, 1.06, .017), at(side * 74, .99, .015), at(side * 76.5, .915, .008)],
         .052, .014, root=.9, tip=.05, belly=.3, c0=.10, c1=.34, groove=.05, n=22)


def mirror():
    """Swap the character's left and right."""
    for o in HAIR.objects:
        for v in o.data.vertices:
            v.co.x = -v.co.x
        o.data.flip_normals()
        if o.name.endswith((" left", " right")):
            o["side"] = "right" if o.name.endswith(" left") else "left"
            o.name = "swap " + o.name
    for o in HAIR.objects:
        if "side" in o:
            o.name = o.name[5:].rsplit(" ", 1)[0] + " " + o["side"]
            del o["side"]


def fit_tile():
    """Shorten hanging hair so it ends inside the icon, just below the chin."""
    for o in HAIR.objects:
        for v in o.data.vertices:
            if o.name.startswith("Tail"):
                v.co.y = .24 + (v.co.y - .24) * .62 if v.co.y > .24 else v.co.y
            low = .755 if o.name.startswith("Braid end") else .84
            if v.co.z < low and not o.name.startswith("Tail"):
                v.co.z = low - (low - v.co.z) * (.30 if o.name.startswith("Braid end") else .56)


def finish(mod, blend, pack_id, colors, rig, mirrored=False):
    """Save blender/<blend> and pack/ in the mod folder, or with --icon only render the icon passes."""
    if ICON:
        fit_tile()
        from icon_passes import render_passes
        render_passes(HAIR, ICON)
        return
    if mirrored:
        mirror()
    # pack settings for the add-on
    if not hasattr(bpy.types.Scene, "hairstyle_pack"):  # add-on not installed in this Blender
        sys.path.insert(0, os.path.dirname(KIT))
        import hairstyle_pack
        hairstyle_pack.register()
    s = bpy.context.scene.hairstyle_pack
    s.collection, s.display_name, s.pack_id = HAIR, HAIR.name, pack_id
    s.sway, s.sway_amount, s.front_locks = rig["sway"], rig["swayAmount"], rig["frontLocks"]
    s.make_icon = False  # icon.png comes from paint_icon.py
    s.colors.clear()
    for name, value in colors:
        c = s.colors.add()
        c.name, c.color = name, [int(value[i:i + 2], 16) / 255 for i in (1, 3, 5)]
    for c in list(bpy.data.collections):
        if c is not HAIR and not c.all_objects:
            bpy.data.collections.remove(c)
    for screen in bpy.data.screens:   # don't save the home folder as the file browser's start folder
        for space in (s for area in screen.areas for s in area.spaces if s.type == "FILE_BROWSER" and s.params):
            space.params.directory = b"//"
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(mod, "blender", blend))

    out = os.path.join(mod, "pack")
    os.makedirs(out, exist_ok=True)
    count, total = load("meshfile").write(HAIR, os.path.join(out, "hair.mesh"), bpy.context.evaluated_depsgraph_get())
    with open(os.path.join(out, "pack.json"), "w") as f:
        json.dump(dict(format=1, id=pack_id, displayName=HAIR.name,
                       colors=[dict(name=n, color=c) for n, c in colors], rig=rig), f, indent=2)
        f.write("\n")
    print(f"BUILT {HAIR.name}: {count} meshes, {total} vertices")
