"""Optional fitting helpers for a hairstyle modelled around the player head (the template's reference head).

Usage:
  blender --background <file.blend> --python-exit-code 1 --python hair_tools.py -- \
      --collection "<Collection name>" [--cover-ears] [--nape-shell] --save

--cover-ears  pushes hair that lies under or inside the ears outward, so the ears don't poke through.
--nape-shell  adds a smooth underlayer behind the ears and at the nape, so no scalp shows between locks.
              Its colors are copied from the nearest hair.

Both change the model in place. Run each once, then check the result in Blender before saving over your
only copy: running a step twice applies it twice. Without --save nothing is written.
Positions assume Blender's axes (Z up, face toward -Y) and the template's head size.
"""
import argparse
import math
import sys

import bpy
from mathutils import Vector


# The player head's ear, measured from the game's head mesh in the fitted (player) space:
# it rises from the skull (|x| ~0.275) to |x| 0.35 over an ellipse centred at y 0.035, z 0.955.
EAR_CENTER_Y, EAR_CENTER_Z = 0.035, 0.955
EAR_RADIUS_Y, EAR_RADIUS_Z = 0.06, 0.08
EAR_SKULL_X, EAR_PEAK_X = 0.275, 0.35
EAR_CLEARANCE = 0.035  # gap kept between the ear and the hair covering it
EAR_SPREAD = 1.8       # how far around the ear the hair is lifted, relative to the ear's size
LAYER_SPACING = 0.015  # keeps stacked layers apart after they are lifted


def clear_ears(meshes):
    """Lift side layers over the ears, as in an ear-covering wolf cut.

    Hair lying under or inside the ear moves outward. The remapping is monotonic in |x|,
    so layers keep their order, and it fades out smoothly around the ear.
    """
    moved = 0
    for obj in meshes:
        world = obj.matrix_world.copy()
        inverse = world.inverted()
        for vertex in obj.data.vertices:
            p = world @ vertex.co
            dy = (p.y - EAR_CENTER_Y) / (EAR_RADIUS_Y * EAR_SPREAD)
            dz = (p.z - EAR_CENTER_Z) / (EAR_RADIUS_Z * EAR_SPREAD)
            r2 = dy * dy + dz * dz
            if r2 >= 1.0 or abs(p.x) < 0.15:
                continue
            # Clearance surface: a dome over the ear that flattens to the skull at the edge.
            dome = (1.0 - r2) ** 0.5
            target = EAR_SKULL_X + (EAR_PEAK_X - EAR_SKULL_X + EAR_CLEARANCE) * dome
            m = LAYER_SPACING
            lifted = target + m * (1.0 + math.tanh((abs(p.x) - target) / m)) * dome
            if lifted > abs(p.x):
                p.x = math.copysign(lifted, p.x)
                vertex.co = inverse @ p
                moved += 1
        obj.data.update()
    return moved


# Player head radius around the vertical axis (fitted space), measured from the game's head mesh.
# Rows: heights; columns: angle from the face (60 = front-side, 180 = back of the head).
HEAD_Z = (0.78, 0.82, 0.86, 0.90, 0.94, 0.98, 1.02, 1.06, 1.10)
HEAD_ANGLE = (60, 75, 90, 105, 120, 135, 150, 165, 180)
HEAD_RADIUS = (
    (0.231, 0.205, 0.179, 0.151, 0.124, 0.109, 0.096, 0.090, 0.092),
    (0.262, 0.245, 0.234, 0.223, 0.203, 0.186, 0.176, 0.171, 0.171),
    (0.277, 0.267, 0.265, 0.257, 0.251, 0.241, 0.231, 0.229, 0.228),
    (0.284, 0.281, 0.305, 0.274, 0.278, 0.274, 0.266, 0.263, 0.263),
    (0.290, 0.289, 0.292, 0.281, 0.289, 0.293, 0.288, 0.285, 0.285),
    (0.293, 0.289, 0.315, 0.296, 0.296, 0.305, 0.302, 0.298, 0.299),
    (0.293, 0.285, 0.326, 0.288, 0.299, 0.310, 0.308, 0.304, 0.306),
    (0.290, 0.281, 0.278, 0.286, 0.298, 0.306, 0.306, 0.304, 0.306),
    (0.281, 0.274, 0.272, 0.281, 0.291, 0.299, 0.299, 0.299, 0.302),
)
SHELL_ANGLES = (85.0, 180.0)   # from just behind the ear around to the back, on both sides
SHELL_HEIGHTS = (0.80, 1.06)   # nape up to under the crown layers
SHELL_GAP = 0.03               # distance kept from the head


def head_radius(angle, z):
    def locate(values, v):
        v = min(max(v, values[0]), values[-1])
        for i in range(len(values) - 1):
            if v <= values[i + 1]:
                return i, (v - values[i]) / (values[i + 1] - values[i])
        return len(values) - 2, 1.0
    i, u = locate(HEAD_Z, z)
    j, w = locate(HEAD_ANGLE, angle)
    r = HEAD_RADIUS
    return ((r[i][j] * (1 - w) + r[i][j + 1] * w) * (1 - u)
            + (r[i + 1][j] * (1 - w) + r[i + 1][j + 1] * w) * u)


def add_nape_shell(meshes, collection):
    """Add a hair underlayer behind the ears and at the nape, so no scalp shows between locks.

    The game's own long hairstyles are a continuous shell here. Colors come from the nearest hair vertex.
    """
    from mathutils.kdtree import KDTree

    points, colors = [], []
    for obj in meshes:
        attr = obj.data.color_attributes.active_color or obj.data.color_attributes[0]
        world = obj.matrix_world
        per_vertex = attr.domain == "POINT"
        for index, vertex in enumerate(obj.data.vertices):
            points.append(world @ vertex.co)
        if per_vertex:
            colors += [tuple(item.color) for item in attr.data]
        else:
            loop_colors = [None] * len(obj.data.vertices)
            for loop in obj.data.loops:
                loop_colors[loop.vertex_index] = tuple(attr.data[loop.index].color)
            colors += [c or (0.2, 0.3, 0.6, 1.0) for c in loop_colors]
    tree = KDTree(len(points))
    for i, p in enumerate(points):
        tree.insert(p, i)
    tree.balance()

    steps_a, steps_z = 28, 10
    verts, cols, faces = [], [], []
    sweep = [SHELL_ANGLES[0] + (360 - 2 * SHELL_ANGLES[0]) * k / steps_a for k in range(steps_a + 1)]
    for k, a in enumerate(sweep):
        side_angle = a if a <= 180 else 360 - a   # same measured profile on both sides
        sign = 1 if a <= 180 else -1
        for m in range(steps_z + 1):
            z = SHELL_HEIGHTS[0] + (SHELL_HEIGHTS[1] - SHELL_HEIGHTS[0]) * m / steps_z
            r = head_radius(side_angle, z) + SHELL_GAP
            rad = math.radians(side_angle)
            p = Vector((sign * math.sin(rad) * r, -math.cos(rad) * r, z))
            verts.append(p)
            cols.append(colors[tree.find(p)[1]])
    rows = steps_z + 1
    for k in range(steps_a):
        for m in range(steps_z):
            a, b = k * rows + m, (k + 1) * rows + m
            faces.append((a, a + 1, b + 1, b))
    mesh = bpy.data.meshes.new("Nape shell")
    mesh.from_pydata([tuple(v) for v in verts], [], faces)
    # Make the normals face away from the head.
    mesh.update()
    centre = Vector((0.0, 0.0, 0.93))
    if mesh.polygons and mesh.polygons[len(faces) // 2].normal.dot(
            mesh.polygons[len(faces) // 2].center - centre) < 0:
        mesh.flip_normals()
    attr = mesh.color_attributes.new(meshes[0].data.color_attributes.active_color_name or "Color", "FLOAT_COLOR", "POINT")
    for i, c in enumerate(cols):
        attr.data[i].color = c
    mesh.color_attributes.active_color = attr
    for poly in mesh.polygons:
        poly.use_smooth = True
    if meshes[0].data.materials:
        mesh.materials.append(meshes[0].data.materials[0])
    shell = bpy.data.objects.new("Nape shell", mesh)
    collection.objects.link(shell)
    shell.select_set(True)
    return shell


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    parser = argparse.ArgumentParser(prog="hair_tools.py")
    parser.add_argument("--collection", required=True)
    parser.add_argument("--cover-ears", action="store_true")
    parser.add_argument("--nape-shell", action="store_true")
    parser.add_argument("--save", action="store_true", help="save the .blend afterwards")
    args = parser.parse_args(argv)
    collection = bpy.data.collections.get(args.collection)
    if collection is None:
        raise RuntimeError(f"No collection named {args.collection!r}.")
    meshes = [o for o in collection.all_objects if o.type == "MESH"]
    if not meshes:
        raise RuntimeError(f"Collection {args.collection!r} has no meshes.")
    if any(not o.data.color_attributes for o in meshes):
        raise RuntimeError("Every mesh needs a color attribute.")
    if args.cover_ears:
        print(f"Moved {clear_ears(meshes)} vertices away from the ears")
    if args.nape_shell:
        if any(o.name.startswith("Nape shell") for o in meshes):
            raise RuntimeError("The collection already has a Nape shell.")
        shell = add_nape_shell(meshes, collection)
        if args.cover_ears:
            clear_ears([shell])
        print("Added Nape shell")
    if args.save:
        bpy.ops.wm.save_mainfile()
        print("Saved", bpy.data.filepath)


if __name__ == "__main__":
    main()
