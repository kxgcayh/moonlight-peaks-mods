"""Command-line export of a collection to hair.mesh. The Blender add-on does the same from a button.

Usage:
  blender --background <file.blend> --python-exit-code 1 --python export_hair_mesh.py -- \
      --collection "<Collection name>" --output <path/to/hair.mesh>
"""
import argparse
import os
import sys

import bpy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from _load import load  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
parser = argparse.ArgumentParser(prog="export_hair_mesh.py")
parser.add_argument("--collection", required=True, help="collection holding the hair meshes")
parser.add_argument("--output", required=True, help="hair.mesh file to write")
args = parser.parse_args(argv)
collection = bpy.data.collections.get(args.collection)
if collection is None:
    raise RuntimeError(f"No collection named {args.collection!r}.")
meshes, vertices = load("meshfile").write(collection, args.output, bpy.context.evaluated_depsgraph_get())
print(f"Wrote {meshes} meshes, {vertices} vertices to {args.output}")
