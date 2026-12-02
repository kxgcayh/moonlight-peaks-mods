"""Command-line fitting helpers. The Blender add-on has the same as buttons (with undo).

Usage:
  blender --background <file.blend> --python-exit-code 1 --python hair_tools.py -- \
      --collection "<Collection name>" [--cover-ears] [--nape-shell] --save

--cover-ears  pushes hair that lies under or inside the ears outward, so the ears don't poke through.
--nape-shell  adds a smooth underlayer behind the ears and at the nape, so no scalp shows between locks.
Both change the model in place; run each once. Without --save nothing is written.
"""
import argparse
import os
import sys

import bpy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from _load import load  # noqa: E402

fitting = load("fitting")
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
if not meshes or any(not o.data.color_attributes for o in meshes):
    raise RuntimeError("The collection needs meshes, each with a color attribute.")
if args.cover_ears:
    print(f"Moved {fitting.clear_ears(meshes)} vertices away from the ears")
if args.nape_shell:
    if any(o.name.startswith("Nape shell") for o in meshes):
        raise RuntimeError("The collection already has a Nape shell.")
    shell = fitting.add_nape_shell(meshes, collection)
    fitting.clear_ears([shell])  # keep the shell itself out of the ears
    print("Added Nape shell")
if args.save:
    bpy.ops.wm.save_mainfile()
    print("Saved", bpy.data.filepath)
