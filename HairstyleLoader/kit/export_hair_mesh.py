"""Export a Blender collection as a Hairstyle Loader hair.mesh. No Unity needed.

Usage (from a terminal):
  blender --background <file.blend> --python-exit-code 1 --python export_hair_mesh.py -- \
      --collection "<Collection name>" --output <path/to/hair.mesh>

Every mesh in the collection is exported with its modifiers applied. Each mesh needs a color
attribute (the active one is used). Hidden objects are exported too; put helpers such as a reference
head in another collection.

Blender is Z-up and right-handed; the game is Y-up and left-handed. A Blender point (x, y, z) is
written as (-x, z, -y), so a model facing Blender's -Y faces forward in game.

hair.mesh format (little-endian):
  int32 magic 0x314D504D ("MPM1"), int32 mesh count, then per mesh:
  int32 vertex count, int32 index count,
  per vertex: float32 position xyz, normal xyz, color rgb (linear),
  int32 triangle indices (clockwise, as Unity expects).
"""
import argparse
import struct
import sys

import bpy

MAGIC = 0x314D504D


def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    parser = argparse.ArgumentParser(prog="export_hair_mesh.py")
    parser.add_argument("--collection", required=True, help="collection holding the hair meshes")
    parser.add_argument("--output", required=True, help="hair.mesh file to write")
    return parser.parse_args(argv)


def to_game(v):
    return (-v[0], v[2], -v[1])


def mesh_data(obj, depsgraph):
    evaluated = obj.evaluated_get(depsgraph)
    mesh = evaluated.to_mesh()
    try:
        mesh.transform(obj.matrix_world)
        if obj.matrix_world.determinant() < 0:
            mesh.flip_normals()
        attr = mesh.color_attributes.active_color or (mesh.color_attributes[0] if mesh.color_attributes else None)
        if attr is None:
            raise RuntimeError(f"{obj.name} has no color attribute.")
        point_colors = attr.domain == "POINT"
        mesh.calc_loop_triangles()
        normals = mesh.corner_normals
        vertices, lookup, indices = [], {}, []
        for tri in mesh.loop_triangles:
            corner_ids = []
            for loop in tri.loops:
                vi = mesh.loops[loop].vertex_index
                n = normals[loop].vector
                c = attr.data[vi if point_colors else loop].color
                key = (vi, round(n.x, 5), round(n.y, 5), round(n.z, 5),
                       round(c[0], 5), round(c[1], 5), round(c[2], 5))
                index = lookup.get(key)
                if index is None:
                    index = lookup[key] = len(vertices)
                    vertices.append((to_game(mesh.vertices[vi].co), to_game(n), (c[0], c[1], c[2])))
                corner_ids.append(index)
            # The axis swap mirrors the mesh, so reverse the winding to keep faces pointing out.
            indices += [corner_ids[0], corner_ids[2], corner_ids[1]]
        return vertices, indices
    finally:
        evaluated.to_mesh_clear()


def main():
    args = parse_args()
    collection = bpy.data.collections.get(args.collection)
    if collection is None:
        raise RuntimeError(f"No collection named {args.collection!r}.")
    objects = sorted((o for o in collection.all_objects if o.type == "MESH"), key=lambda o: o.name)
    if not objects:
        raise RuntimeError(f"Collection {args.collection!r} has no meshes.")
    if len(objects) > 256:
        raise RuntimeError("hair.mesh holds at most 256 meshes.")
    depsgraph = bpy.context.evaluated_depsgraph_get()
    with open(args.output, "wb") as out:
        out.write(struct.pack("<ii", MAGIC, len(objects)))
        total = 0
        for obj in objects:
            vertices, indices = mesh_data(obj, depsgraph)
            if len(vertices) > 100_000:
                raise RuntimeError(f"{obj.name} has more than 100,000 vertices.")
            out.write(struct.pack("<ii", len(vertices), len(indices)))
            for position, normal, color in vertices:
                out.write(struct.pack("<9f", *position, *normal, *color))
            out.write(struct.pack(f"<{len(indices)}i", *indices))
            total += len(vertices)
    print(f"Wrote {len(objects)} meshes, {total} vertices to {args.output}")


main()
