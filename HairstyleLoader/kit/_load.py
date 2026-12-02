"""Loads a module from hairstyle_pack/ by file, without the add-on's __init__ (which needs Blender's UI)."""
import importlib.util
import os


def load(name):
    path = os.path.join(os.path.dirname(os.path.abspath(__file__)), "hairstyle_pack", name + ".py")
    spec = importlib.util.spec_from_file_location("hairstyle_pack_" + name, path)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module
