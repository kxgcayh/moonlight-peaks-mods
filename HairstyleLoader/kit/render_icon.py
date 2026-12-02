"""Command-line icon render; see hairstyle_pack/icon_render.py for the options.

Usage:
  blender --background <file.blend> --python render_icon.py -- --collection "<Collection name>" --out <folder>
"""
import os
import runpy

runpy.run_path(os.path.join(os.path.dirname(os.path.abspath(__file__)), "hairstyle_pack", "icon_render.py"),
               run_name="__main__")
